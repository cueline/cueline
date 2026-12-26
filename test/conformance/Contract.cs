extern alias JsonEverything;

using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;

using Cueline.Artifacts;
using Cueline.Tests;

using JsonEverything::Json.Schema;

using Xunit;

namespace Cueline.Conformance;

/// <summary>
/// The recording contract (<c>docs/contract</c>) against the code that writes and reads it.
/// <para>
/// The schemas are what an SDK in another language is written against, so they have to be true of
/// every file the .NET side writes — and complete, or that SDK writes a file the renderer reads
/// differently. Both directions are checked: every frozen case and every writer validates, and every
/// field the code knows is in the schema and nothing else is.
/// </para>
/// </summary>
[Trait("Category", "Conformance")]
public sealed partial class Contract
{
    /// <summary>The schema of each file, and the type the code reads and writes it as.</summary>
    private static readonly (string Schema, Type Document)[] Files =
    [
        ("steps.schema.json", typeof(StepsDocument)),
        ("timeline.schema.json", typeof(TimelineDocument)),
        ("voice.schema.json", typeof(VoiceDocument)),
        ("actions.schema.json", typeof(ActionsDocument)),
        ("stills.schema.json", typeof(StillsDocument)),
        ("redactions.schema.json", typeof(RedactionsDocument)),
        ("stories.schema.json", typeof(StoriesDocument)),
    ];

    private static readonly JsonSerializerOptions Shape = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    private static readonly ConcurrentDictionary<string, JsonSchema> Loaded = new(StringComparer.Ordinal);

    /// <summary>The frozen cases, one test each.</summary>
    public static TheoryData<string> Cases() => [.. Case.Frozen()];

    /// <summary>
    /// Why: the frozen cases are what every SDK is held to, so they are the first files the schemas
    /// must accept. A case that fails its schema means either the schema is wrong about a file Cueline
    /// really writes, or the case holds something the renderer should never have been given.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void Every_file_of_a_frozen_case_follows_its_schema(string name)
    {
        var folder = Path.Combine(Sandbox.Cases, name);

        Valid("steps.schema.json", File.ReadAllText(Path.Combine(folder, StepsFile.FileName)), name);
        Valid("voice.schema.json", File.ReadAllText(Path.Combine(folder, VoiceFile.FileName)), name);

        foreach (var timeline in Directory.GetFiles(folder, TimelineFile.FileName, SearchOption.AllDirectories))
            Valid("timeline.schema.json", File.ReadAllText(timeline), name);
    }

    /// <summary>
    /// Why: the cases do not use every field — no case has an intrusion or a frames-only run — so the
    /// writers themselves are asked for files with every optional part present, and each must follow
    /// its schema. A writer that grows a field the schema does not allow fails here.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_writer_makes_files_that_follow_their_schemas()
    {
        var timeline = new Timeline(
            [
                new TimelineStep(1, TimeSpan.FromMilliseconds(4200), TimeSpan.FromMilliseconds(5100), TimeSpan.FromMilliseconds(9000), [new Mark(10, 20, 300, 40)],
                    new InsetPicture([1, 2, 3], 640, 400, new PixelRect(5, 6, 70, 80), Density: 2)),
                new TimelineStep(2, TimeSpan.FromMilliseconds(9000), TimeSpan.FromMilliseconds(9100), TimeSpan.FromMilliseconds(12000), [], Still: new StepStill("stills/step-02.png", "stills/step-02-control.png")),
            ],
            [new TimelineCut(TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(4000))]);
        var takes = new[]
        {
            new Take(0, "record/take.webm", TimeSpan.Zero, TimeSpan.FromMilliseconds(13000), TimeSpan.FromMilliseconds(3900), [new Intrusion(TimeSpan.FromMilliseconds(500), "Teams", "ms-teams.exe", Notification: true)]),
        };

        Valid("timeline.schema.json", TimelineFile.ToJson(timeline, takes), "TimelineFile");

        var scratch = Directory.CreateTempSubdirectory("cueline-contract-").FullName;

        try
        {
            Valid("actions.schema.json", File.ReadAllText(ActionsFile.Write(timeline, new string('a', 64), scratch)), "ActionsFile");
            Valid("stills.schema.json", File.ReadAllText(StillsFile.Write(timeline, scratch)), "StillsFile");
            Valid("redactions.schema.json", File.ReadAllText(RedactionsFile.Write(3, scratch)), "RedactionsFile");
            Valid("redactions.schema.json", File.ReadAllText(RedactionsFile.Write(3, scratch, [new UnreadSelector("p[a", "step 2")])), "RedactionsFile with unread");
        }
        finally
        {
            Directory.Delete(scratch, recursive: true);
        }

        Valid("voice.schema.json", Json.ToText(new VoiceDocument(
            Json.FormatVersion,
            "a-story",
            new Dictionary<string, VoiceLanguage>
            {
                ["en"] = new("en-US-AvaNeural", [new VoiceStepEntry(1, 2400, [new VoiceClip("voice/en/1-0.wav", 2400, [new VoiceWord("Click", 0, 300)])])]),
            },
            new Dictionary<string, int> { ["1"] = 2400 })), "VoiceDocument");

        Valid("stories.schema.json", Json.ToText(new StoriesDocument(
            Json.FormatVersion, [new StoryEntry("a-story", 1, "A story"), new StoryEntry("another")])), "StoriesDocument");

        foreach (var story in Case.Stories())
            Valid("steps.schema.json", StepsFile.ToJson(story), story.Slug);
    }

    /// <summary>
    /// Why: a schema that validates is not yet a schema that is complete. Every field the code reads
    /// and writes has to be described, and nothing the code does not know may be — otherwise an SDK
    /// written from the schema writes a field the renderer ignores, or never writes one it needs. The
    /// fields are taken from the types themselves, through the same System.Text.Json contract the
    /// files are written with, so adding a field to a document fails here until the schema has it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_field_the_code_knows_is_in_the_schema_and_nothing_else_is()
    {
        foreach (var (schema, document) in Files)
        {
            var code = new SortedSet<string>(StringComparer.Ordinal);
            Walk(document, null, code, []);

            var described = SchemaKeys(schema);

            Assert.True(
                code.SetEquals(described),
                $"{schema} and {document.Name} disagree. Only in the code: {string.Join(", ", code.Except(described))}. " +
                $"Only in the schema: {string.Join(", ", described.Except(code))}.");
        }
    }

    /// <summary>
    /// Why: what the code always writes, a reader may count on; what it leaves out when there is
    /// nothing to say, a reader must not. The schema's "required" has to be exactly the fields the
    /// code cannot leave out — a required field that is sometimes absent rejects real files, and an
    /// optional one that is always there lets an SDK skip something the renderer needs.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_field_the_code_always_writes_is_required_and_no_other_is()
    {
        foreach (var (schema, document) in Files)
        {
            var code = new SortedSet<string>(StringComparer.Ordinal);
            Required(document, null, code, []);

            var described = SchemaRequired(schema);

            Assert.True(
                code.SetEquals(described),
                $"{schema} and {document.Name} disagree about what is required. Required by the code only: " +
                $"{string.Join(", ", code.Except(described))}. Required by the schema only: {string.Join(", ", described.Except(code))}.");
        }
    }

    /// <summary>
    /// Why: the environment is half of the contract — a test in another language learns what to do
    /// and where to write from nothing else. Every CUELINE_ variable named anywhere in Cueline's
    /// source has to be in environment.schema.json, and the schema may name none that nothing uses.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_CUELINE_variable_in_the_source_is_in_the_environment_schema_and_nothing_else_is()
    {
        var root = Path.GetFullPath(Path.Combine(Sandbox.Root, "..", ".."));
        var named = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var folder in new[] { "src", "test" })
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                    continue;

                foreach (Match match in VariableLiteral().Matches(File.ReadAllText(file)))
                    named.Add(match.Groups[1].Value);
            }
        }

        using var schema = JsonDocument.Parse(SchemaText("environment.schema.json"));
        var described = new SortedSet<string>(
            schema.RootElement.GetProperty("properties").EnumerateObject().Select(p => p.Name), StringComparer.Ordinal);

        Assert.True(
            named.SetEquals(described),
            $"Only in the source: {string.Join(", ", named.Except(described))}. Only in the schema: {string.Join(", ", described.Except(named))}.");

        // Every variable cueline render sets for a test is said to be set by cueline.
        foreach (var variable in ContractEnvironment.SetForTests)
        {
            var setBy = schema.RootElement.GetProperty("properties").GetProperty(variable).GetProperty("x-cueline-setBy").GetString();

            Assert.StartsWith("cueline", setBy, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Why: the page people read is the contract as much as the schemas are. Every schema and every
    /// variable a test is given must be named in docs/contract/README.md, or a reader of the page
    /// never learns it exists.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_written_contract_names_every_file_and_every_variable()
    {
        var page = File.ReadAllText(Path.Combine(ContractFolder, "README.md"));

        foreach (var (schema, _) in Files)
        {
            Assert.Contains(schema, page, StringComparison.Ordinal);
        }

        foreach (var variable in ContractEnvironment.SetForTests)
        {
            Assert.Contains(variable, page, StringComparison.Ordinal);
        }

        Assert.Contains($"\"cueline\": \"{Json.FormatVersion}\"", page, StringComparison.Ordinal);
    }

    /// <summary>Where the contract is published from.</summary>
    internal static string ContractFolder => Path.GetFullPath(Path.Combine(Sandbox.Root, "..", "..", "docs", "contract"));

    /// <summary>Fails with every error the schema found, naming the file.</summary>
    internal static void Valid(string schema, string json, string what)
    {
        using var document = JsonDocument.Parse(json);
        var results = Load(schema).Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });

        if (results.IsValid)
            return;

        var errors = (results.Details ?? [])
            .Where(d => d.Errors is { Count: > 0 })
            .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"))
            .Take(10);

        Assert.Fail($"{what} does not follow {schema}:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
    }

    private static JsonSchema Load(string name) => Loaded.GetOrAdd(name, n => JsonSchema.FromText(SchemaText(n)));

    private static string SchemaText(string name) => File.ReadAllText(Path.Combine(ContractFolder, name));

    [GeneratedRegex("\"(CUELINE_[A-Z0-9_]+)\"")]
    private static partial Regex VariableLiteral();

    private static void Walk(Type type, string? prefix, SortedSet<string> keys, HashSet<Type> seen)
        => JsonKeys.Walk(InfoOf, type, prefix, _ => true, (path, _) => keys.Add(path), seen);

    /// <summary>Every key the code always writes: neither its property nor its parameter may be null.</summary>
    private static void Required(Type type, string? prefix, SortedSet<string> keys, HashSet<Type> seen)
        => JsonKeys.Walk(InfoOf, type, prefix, _ => true, (path, property) =>
        {
            if (property is null)
                return;

            var canBeNull = property.AssociatedParameter is { } parameter ? parameter.IsNullable : property.IsSetNullable;

            if (!canBeNull && Nullable.GetUnderlyingType(property.PropertyType) is null)
                keys.Add(path);
        }, seen);

    private static JsonTypeInfo InfoOf(Type type) => Shape.GetTypeInfo(Nullable.GetUnderlyingType(type) ?? type);

    private static SortedSet<string> SchemaKeys(string name)
    {
        using var schema = JsonDocument.Parse(SchemaText(name));
        var keys = new SortedSet<string>(StringComparer.Ordinal);

        Collect(schema.RootElement, schema.RootElement, null, keys, required: null);

        return keys;
    }

    private static SortedSet<string> SchemaRequired(string name)
    {
        using var schema = JsonDocument.Parse(SchemaText(name));
        var required = new SortedSet<string>(StringComparer.Ordinal);

        Collect(schema.RootElement, schema.RootElement, null, new SortedSet<string>(StringComparer.Ordinal), required);

        return required;
    }

    /// <summary>
    /// Every key a schema describes as a dotted path — a map's own keys as <c>*</c>, an array's items
    /// under the array's own key — with every local <c>$ref</c> followed.
    /// </summary>
    private static void Collect(JsonElement root, JsonElement node, string? prefix, SortedSet<string> keys, SortedSet<string>? required)
    {
        node = Resolve(root, node);

        if (node.ValueKind != JsonValueKind.Object)
            return;

        if (node.TryGetProperty("properties", out var properties))
        {
            var mandatory = node.TryGetProperty("required", out var listed)
                ? listed.EnumerateArray().Select(r => r.GetString()!).ToHashSet(StringComparer.Ordinal)
                : [];

            foreach (var property in properties.EnumerateObject())
            {
                var path = Join(prefix, property.Name);

                keys.Add(path);

                if (mandatory.Contains(property.Name))
                    required?.Add(path);

                Collect(root, property.Value, path, keys, required);
            }
        }

        if (node.TryGetProperty("additionalProperties", out var values) && values.ValueKind == JsonValueKind.Object)
        {
            keys.Add(Join(prefix, "*"));
            Collect(root, values, Join(prefix, "*"), keys, required);
        }

        if (node.TryGetProperty("items", out var items))
            Collect(root, items, prefix, keys, required);
    }

    private static JsonElement Resolve(JsonElement root, JsonElement node)
    {
        while (node.ValueKind == JsonValueKind.Object && node.TryGetProperty("$ref", out var reference))
        {
            var target = root;

            foreach (var part in reference.GetString()!.TrimStart('#', '/').Split('/'))
                target = target.GetProperty(part);

            // A node with a $ref and a description of its own: the description stays, the shape is the target's.
            node = target;
        }

        return node;
    }

    private static string Join(string? prefix, string name) => prefix is null ? name : $"{prefix}.{name}";
}

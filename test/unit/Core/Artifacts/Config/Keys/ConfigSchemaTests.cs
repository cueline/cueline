using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>
/// The schema of <c>cueline.json</c> against the code that reads the file.
/// <para>
/// The keys the code reads are taken from <see cref="ProjectConfig"/> itself, through the same
/// System.Text.Json contract <see cref="ProjectConfig.Load"/> deserializes with — not from a list
/// kept by hand, and not by searching the source. Adding a setting to <c>ProjectConfig</c> (or to
/// any entry below it) is therefore enough to fail these tests until the schema describes it.
/// </para>
/// </summary>
public sealed class ConfigSchemaTests : IDisposable
{
    private static readonly JsonSerializerOptions Contract = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    private readonly TempFolder root = new();

    /// <summary>
    /// Why: the schema is only worth having if it is complete and true. A key the code reads and the
    /// schema lacks is a setting nobody can discover from the editor, and one the editor flags as an
    /// error although it works; a key the schema lists and nothing reads is a "magic string" that does
    /// nothing. Whoever adds a setting to cueline.json (the lexicon, say) has to describe it here too,
    /// and whoever removes one has to take it out.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_key_the_code_reads_is_in_the_schema_and_nothing_else_is()
    {
        var read = KeysTheCodeReads();
        var described = ConfigSchema.Keys();

        Assert.Empty(read.Except(described).Order(StringComparer.Ordinal));
        Assert.Empty(described.Except(read).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Why: the point of the schema is the explanation on hover — Visual Studio shows "description",
    /// VS Code "markdownDescription". A key without both shows nothing in one of the two editors.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_key_explains_itself_in_both_editors()
    {
        foreach (var (key, node) in ConfigSchema.Nodes())
        {
            // The values of a map of plain strings (pronounce.*.*, look.watermark.notice.*) are text, not settings.
            if (key.EndsWith(".*", StringComparison.Ordinal) && !node.TryGetProperty("properties", out _)
                && !node.TryGetProperty("additionalProperties", out _))
                continue;

            Assert.True(
                node.TryGetProperty("description", out var plain) && plain.GetString() is { Length: > 0 },
                $"\"{key}\" has no description.");
            Assert.True(
                node.TryGetProperty("markdownDescription", out var markdown) && markdown.GetString() is { Length: > 0 },
                $"\"{key}\" has no markdownDescription.");
        }
    }

    /// <summary>
    /// Why: an editor offers the schema's default as the value to type. A default that is not what
    /// Cueline does when the key is left out would teach people something false about their films.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_default_in_the_schema_is_what_the_code_does_without_the_key()
    {
        var nodes = ConfigSchema.Nodes();
        var compared = 0;

        foreach (var (key, value) in DefaultsTheCodeHas())
        {
            if (!nodes.TryGetValue(key, out var node) || !node.TryGetProperty("default", out var stated))
                continue;

            Assert.True(JsonElement.DeepEquals(value, stated), $"\"{key}\": the schema says {stated}, the code {value}.");
            compared++;
        }

        // Not vacuous: most settings have a default worth stating.
        Assert.True(compared > 25, $"Only {compared} defaults were compared.");

        // Null in the code means "decided where it is used"; the schema names what that decision is.
        Assert.Equal(Highlights.Default.ToString().ToLowerInvariant(), nodes["look.highlight"].GetProperty("default").GetString());
        Assert.Equal(Scrolls.Default.Name(), nodes["look.scroll"].GetProperty("default").GetString());
        Assert.Equal("ripple", nodes["look.click.mark"].GetProperty("default").GetString());
        Assert.Equal(ClickMark.Default.Size, nodes["look.click.size"].GetProperty("default").GetInt32());
    }

    /// <summary>
    /// Why: the values an editor offers for a key have to be exactly the values Cueline accepts — one
    /// it refuses is a film that stops, and one it is missing is a choice nobody hears about. Each list
    /// is checked against the code that parses the setting.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_value_the_schema_offers_is_one_the_code_accepts()
    {
        Assert.Equal(
            Enum.GetValues<Highlight>().Select(h => h.ToString().ToLowerInvariant()),
            Offered("look.highlight"));
        Assert.All(Offered("look.highlight"), name => Highlights.Parse(name));

        Assert.Equal(Enum.GetValues<Scroll>().Select(s => s.Name()), Offered("look.scroll"));
        Assert.All(Offered("look.scroll"), name => Scrolls.Parse(name));

        Assert.Equal(InsetPlaces.Names.Order(StringComparer.Ordinal), Offered("look.inset.position").Order(StringComparer.Ordinal));

        Assert.Equal(new[] { "fail", "warn", "off" }, Offered("encoding.slateCheck"));
        Assert.All(Offered("encoding.slateCheck"), mode => Assert.Equal(mode, Cut.SlateCheckMode(mode)));

        Assert.Equal(new[] { "ripple", "none" }, Offered("look.click.mark"));
        Assert.All(Offered("look.click.mark"), mark => ClickMark.From(new ClickEntry { Mark = mark }));

        // Built-in engines are offered by name; any other name is an engine of the project's own.
        var engine = ConfigSchema.Nodes()["voices.*.engine"];
        var offered = engine.GetProperty("anyOf")[0].GetProperty("enum").EnumerateArray().Select(e => e.GetString()!);

        Assert.Equal(new[] { "piper" }.Concat(CloudEngines.Names), offered);
    }

    /// <summary>
    /// Why: an editor finds the schema only through "$schema" at the top of the file, so every project
    /// cueline init writes has to carry it — pointing at the address the schema is published at — and
    /// the file must still read exactly as before, since Cueline itself ignores the key.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Init_writes_the_schema_address_and_the_file_still_reads()
    {
        var written = Templates.ConfigFor(new InitOptions());
        var everything = Templates.ConfigFor(new InitOptions
        {
            Start = "https://example.com/app",
            Films = "films",
            Click = new ClickEntry { Mark = "ripple", Color = "#ff3b30", Size = 50 },
        });

        Assert.Contains($"\"$schema\": \"{ConfigSchema.Url}\"", written);
        Assert.Contains($"\"$schema\": \"{ConfigSchema.Url}\"", everything);

        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), written);

        Assert.Equal(new[] { "en" }, ProjectConfig.Load(root).Languages);
        Assert.Empty(ConfigSchema.UnknownKeys(written));
        Assert.Empty(ConfigSchema.UnknownKeys(everything));

        using var schema = JsonDocument.Parse(ConfigSchema.Text);
        Assert.Equal(ConfigSchema.Url, schema.RootElement.GetProperty("$id").GetString());
    }

    /// <summary>
    /// Why: one schema file, published from docs/ and embedded in the tool by a link to the same path.
    /// Were the link ever replaced by a copy, the tool and the site would drift apart without a word.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_tool_carries_the_same_schema_the_site_publishes()
    {
        var published = File.ReadAllText(Path.Combine(Repository(), "docs", "schema", "cueline.schema.json"));

        Assert.Equal(published.ReplaceLineEndings(), ConfigSchema.Text.ReplaceLineEndings());
    }

    /// <summary>
    /// Why: the examples are what people copy. Each must point at the schema and use no key the schema
    /// does not know — an example with a typo would be copied into every project that starts from it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_example_points_at_the_schema_and_uses_only_known_keys()
    {
        var examples = new[] { "atlas", "atlas-selenium" }
            .SelectMany(fixture => Directory.GetFiles(Path.Combine(Repository(), "test", "fixtures", fixture), ProjectConfig.FileName, SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(examples);

        foreach (var example in examples)
        {
            var text = File.ReadAllText(example);

            Assert.Contains($"\"$schema\": \"{ConfigSchema.Url}\"", text);
            Assert.Empty(ConfigSchema.UnknownKeys(text));
        }
    }

    /// <summary>
    /// Why: a misspelt key is ignored when the file is read — "higlight": "outline" leaves every film
    /// dimmed and nothing says why. Doctor names it, with its full path, inside maps and lists of
    /// voices too; a key in another case is not a typo, because the file is read without regard to
    /// case; and "$schema" is not one either.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Doctor_names_every_key_cueline_does_not_read()
    {
        var lines = Doctor.UnknownSettings("""
            {
              // A comment, and a trailing comma: both allowed.
              "$schema": "https://example.com/anything.json",
              "Languages": ["en"],
              "voices": { "en": { "engine": "piper", "voice": "x", "speed": "fast" } },
              "pronounce": { "app": { "default": "Zorbic", "pl": "Zorpik" } },
              "look": { "higlight": "outline", "inset": { "position": "left" } },
              "lexicn": {},
            }
            """);

        Assert.Equal(3, lines.Count);
        Assert.Contains(lines, l => l.Contains("\"voices.en.speed\"", StringComparison.Ordinal) && l.Contains("WARNING", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("\"look.higlight\"", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("\"lexicn\"", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: the warning is only useful where people look — the doctor run itself — and it must stay a
    /// warning: an unknown key is no reason to fail a build or to list a fix that is not one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_warns_about_an_unknown_key_without_counting_it_as_a_fix()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, ProjectConfig.FileName),
            """{ "languages": ["pl"], "voices": { "pl": { "engine": "piper", "voice": "pl.onnx" } }, "captur": {} }""");

        using var warned = new StringWriter();
        var warnedExit = await Doctor.RunAsync(root, warned);

        File.WriteAllText(
            Path.Combine(root, ProjectConfig.FileName),
            """{ "languages": ["pl"], "voices": { "pl": { "engine": "piper", "voice": "pl.onnx" } } }""");

        using var clean = new StringWriter();
        var cleanExit = await Doctor.RunAsync(root, clean);

        Assert.Contains("WARNING — \"captur\" in cueline.json is not a setting Cueline reads", warned.ToString());

        // Apart from the warning itself, the run is the same: same exit code, same things to sort out.
        Assert.Equal(cleanExit, warnedExit);
        Assert.Equal(
            clean.ToString(),
            string.Join(
                Environment.NewLine,
                warned.ToString().Split(Environment.NewLine).Where(l => !l.StartsWith("setting ", StringComparison.Ordinal))));
    }

    /// <summary>
    /// Why: a setting the code takes as "left out" when it is null must not be underlined when a file
    /// says null — <c>"page": null</c>, <c>"crf": null</c> for a hardware encoder. Each nullable property
    /// of the code has to allow null in the schema.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_setting_the_code_takes_as_null_allows_null_in_the_schema()
    {
        var nodes = ConfigSchema.Nodes();
        var nullable = NullableKeys();

        Assert.NotEmpty(nullable);

        foreach (var key in nullable)
        {
            var type = nodes[key].GetProperty("type");
            var types = type.ValueKind == JsonValueKind.Array
                ? type.EnumerateArray().Select(t => t.GetString()).ToList()
                : [type.GetString()];

            Assert.True(types.Contains("null"), $"\"{key}\" can be null in the code, but the schema does not allow it.");

            if (nodes[key].TryGetProperty("enum", out var values))
                Assert.Contains(values.EnumerateArray(), v => v.ValueKind == JsonValueKind.Null);
        }
    }

    /// <summary>
    /// Why: a range the editor accepts and the cut refuses is a film that stops after a long recording.
    /// The inset's size is bounded in the code; the schema has to name the same bounds.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_range_the_schema_states_is_the_one_the_code_holds_to()
    {
        var size = ConfigSchema.Nodes()["look.inset.size"];

        Assert.Equal(InsetLook.MinSize, size.GetProperty("minimum").GetDouble());
        Assert.Equal(InsetLook.MaxSize, size.GetProperty("maximum").GetDouble());

        var click = ConfigSchema.Nodes()["look.click.size"];

        Assert.Equal(ClickMark.MinSize, click.GetProperty("minimum").GetInt32());
        Assert.Equal(ClickMark.MaxSize, click.GetProperty("maximum").GetInt32());
    }

    /// <summary>Every key whose property the code declares nullable — left out and null mean the same.</summary>
    private static List<string> NullableKeys()
    {
        var keys = new List<string>();

        Nullables(typeof(ProjectConfig), prefix: null, keys, []);

        return keys;
    }

    private static void Nullables(Type type, string? prefix, List<string> keys, HashSet<Type> seen)
    {
        var info = Contract.GetTypeInfo(type);

        switch (info.Kind)
        {
            case JsonTypeInfoKind.Object when seen.Add(type):
                foreach (var property in info.Properties.Where(Readable))
                {
                    var path = Join(prefix, property.Name);
                    var canBeNull = property.AssociatedParameter is { } parameter ? parameter.IsNullable : property.IsSetNullable;

                    if (canBeNull)
                        keys.Add(path);

                    Nullables(Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType, path, keys, seen);
                }

                seen.Remove(type);
                break;

            case JsonTypeInfoKind.Dictionary:
                Nullables(info.ElementType!, Join(prefix, "*"), keys, seen);
                break;
        }
    }

    /// <summary>Every key <see cref="ProjectConfig.Load"/> can fill, as a dotted path; a map's own keys are <c>*</c>.</summary>
    private static SortedSet<string> KeysTheCodeReads()
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);

        Walk(typeof(ProjectConfig), prefix: null, keys, []);

        return keys;
    }

    private static void Walk(Type type, string? prefix, SortedSet<string> keys, HashSet<Type> seen)
        => JsonKeys.Walk(Contract.GetTypeInfo, type, prefix, Readable, (path, _) => keys.Add(path), seen);

    /// <summary>
    /// What the code does when each key is left out: the value a fresh entry carries, for every entry
    /// that can be made without arguments. Null means "decided elsewhere", and is not compared.
    /// </summary>
    private static List<(string Key, JsonElement Value)> DefaultsTheCodeHas()
    {
        var found = new List<(string, JsonElement)>();

        Defaults(typeof(ProjectConfig), prefix: null, found);

        return found;
    }

    private static void Defaults(Type type, string? prefix, List<(string, JsonElement)> found)
    {
        var info = Contract.GetTypeInfo(type);

        if (info.Kind == JsonTypeInfoKind.Dictionary)
        {
            Defaults(info.ElementType!, Join(prefix, "*"), found);
            return;
        }

        if (info.Kind != JsonTypeInfoKind.Object || type.GetConstructor(Type.EmptyTypes) is null)
            return;

        var fresh = JsonSerializer.SerializeToElement(Activator.CreateInstance(type), type, Contract);

        foreach (var property in info.Properties.Where(Readable))
        {
            var path = Join(prefix, property.Name);

            if (fresh.TryGetProperty(property.Name, out var value) && value.ValueKind != JsonValueKind.Null)
                found.Add((path, value.Clone()));

            Defaults(Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType, path, found);
        }
    }

    /// <summary>A property the file can set: not one only computed from the others.</summary>
    private static bool Readable(JsonPropertyInfo property)
        => property.Set is not null || property.AssociatedParameter is not null;

    private static string[] Offered(string key)
        => [.. ConfigSchema.Nodes()[key].GetProperty("enum").EnumerateArray()
            .Where(e => e.ValueKind != JsonValueKind.Null)
            .Select(e => e.GetString()!)];

    private static string Join(string? prefix, string name) => prefix is null ? name : $"{prefix}.{name}";

    private static string Repository() => SourceTree.Root;

    public void Dispose() => root.Dispose();
}

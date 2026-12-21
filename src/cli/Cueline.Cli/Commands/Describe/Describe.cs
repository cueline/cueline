using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// <c>cueline describe [&lt;assembly&gt;] --json [--story &lt;slug&gt;] [--lang &lt;code&gt;]</c>:
/// everything a project needs to know about its films, from the one place that knows it —
/// <c>cueline.json</c> with its lines, variants and the stories' own settings laid over it.
/// <para>
/// A project's own scripts — a page that lists the films, a step that uploads them — ask here rather
/// than work out Cueline's layout themselves or read its working files: where each film, its
/// subtitles and its frames are (or will be, once rendered), what each story is called and says, and
/// the settings each film is made with. The answer is the same shape whatever is asked;
/// <c>--story</c> and <c>--lang</c> only leave things out. Cueline does not know what it is for.
/// </para>
/// <para>
/// Without an assembly the project is found from the folder the command is run in, as
/// <c>cueline mcp</c> finds it: a project whose stories are played through <c>"test.command"</c> is
/// asked for them through the contract (a listing run, then a describing run per story); otherwise
/// the newest build of its test project is read.
/// </para>
/// </summary>
internal static partial class Describe
{
    /// <summary>The options that take a value.</summary>
    private static readonly string[] Valued = ["--story", "--lang"];

    private static readonly JsonSerializerOptions Writing = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions Printing = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Runs the command with the arguments after <c>describe</c>.</summary>
    public static Task<int> RunAsync(string[] args)
        => (args ?? throw new ArgumentNullException(nameof(args))).Contains("--json")
            ? JsonOutput.ToStandardAsync(json => RunAsync(args, Directory.GetCurrentDirectory(), json))
            : RunAsync(args, Directory.GetCurrentDirectory(), Console.Out);

    /// <summary>Runs the command from a folder, writing to <paramref name="output"/>.</summary>
    internal static async Task<int> RunAsync(string[] args, string from, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);

        var json = args.Contains("--json");
        var story = Arguments.Option(args, "--story");
        var language = Arguments.Language(args, "--lang");
        var assembly = Arguments.Positional(args, Valued);

        foreach (var unknown in args.Where((a, at) => a.StartsWith('-') && a != "--json" && !Valued.Contains(a)
                     && !(at > 0 && Valued.Contains(args[at - 1]))))
            throw new CuelineException($"'cueline describe' does not take '{unknown}'. It takes [<assembly>] [--json] [--story <slug>] [--lang <code>].");

        // Reading the stories runs the project's code, and playing them runs its tests; what either
        // prints must not land in the JSON, so it goes to the error stream meanwhile.
        var chatter = json ? Console.Error : null;
        var console = Console.Out;

        if (json)
            Console.SetOut(Console.Error);

        JsonObject described;

        try
        {
            var (workspace, stories, everyone) = await ReadAsync(assembly, from, story, chatter);

            described = Build(workspace, stories, everyone, story, language);
        }
        finally
        {
            if (json)
                Console.SetOut(console);
        }

        if (json)
            output.WriteLine(ToText(described));
        else
            Summary(described, output);

        return 0;
    }

    /// <summary>The document as text: indented, letters left as they are, <c>\n</c> line endings on every system.</summary>
    internal static string ToText(JsonNode node)
        => node.ToJsonString(Printing).Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>
    /// Finds the project and reads its stories: those to describe (all, or the one asked for), and every
    /// story's slug, order and line — what the numbers of a line are counted from.
    /// </summary>
    private static async Task<(Workspace Workspace, IReadOnlyList<DescribedStory> Stories, IReadOnlyList<StoryPlace> Everyone)> ReadAsync(
        string? assembly, string from, string? story, TextWriter? chatter)
    {
        if (assembly is null)
        {
            var root = ProjectRoot.Find(from)
                ?? throw new CuelineException(
                    $"There is no {ProjectConfig.FileName} in '{Path.GetFullPath(from)}' or above it. Run 'cueline describe' " +
                    "inside the project, or name the built test assembly: cueline describe <assembly> --json.");

            if (!string.IsNullOrWhiteSpace(ProjectConfig.Load(root).Test.Command))
                return await ReadContractAsync(Workspace.ForProject(root), story, chatter);

            try
            {
                assembly = Mcp.McpProject.Open(root, null).Assembly(null).Assembly;
            }
            catch (ModelContextProtocol.McpException ex)
            {
                throw new CuelineException(ex.Message);
            }
        }

        var workspace = Workspace.For(assembly);
        var found = workspace.Assembly.Stories();

        if (story is not null && !found.ContainsKey(story))
            throw new CuelineException(
                $"No story publishes as '{story}'. This assembly has: {string.Join(", ", found.Keys.Order(StringComparer.Ordinal))}.");

        var described = found.Values
            .Where(f => story is null || f.Story.Slug == story)
            .Select(f => new DescribedStory(StepsFile.ToDocument(f.Story), f.Type.Name, f.Type.FullName ?? f.Type.Name))
            .ToList();

        return (workspace, described, [.. found.Values.Select(f => new StoryPlace(f.Story.Slug, f.Story.Order, f.Story.Line))]);
    }

    private static async Task<(Workspace, IReadOnlyList<DescribedStory>, IReadOnlyList<StoryPlace>)> ReadContractAsync(
        Workspace workspace, string? story, TextWriter? chatter)
    {
        var listed = await ContractRunner.ListAsync(workspace, chatter);

        if (story is not null && listed.Stories.All(s => s.Slug != story))
            throw new CuelineException(
                $"No story publishes as '{story}'. The tests listed: {string.Join(", ", listed.Stories.Select(s => s.Slug).Order(StringComparer.Ordinal))}.");

        var described = new List<DescribedStory>();

        foreach (var entry in listed.Stories.Where(s => story is null || s.Slug == story))
        {
            await ContractRunner.PlayAsync(workspace, entry.Slug, null, RunKind.Describe, chatter);

            described.Add(new DescribedStory(
                StepsReader.Read(workspace.ArtifactsFor(entry.Slug)), null, null));
        }

        return (workspace, described, [.. listed.Stories.Select(s => new StoryPlace(s.Slug, s.Order ?? 0, s.Line))]);
    }

    /// <summary>
    /// The answer: the project's settings, resolved, and every story's film — where its files are or
    /// will be, what it says, and what it is made with.
    /// </summary>
    /// <param name="workspace">The project.</param>
    /// <param name="stories">The stories to describe.</param>
    /// <param name="everyone">Every story of the project, described or not: the numbers in a line are counted over all of them.</param>
    /// <param name="story">Only this story, or <c>null</c> for every one.</param>
    /// <param name="language">Only this language, or <c>null</c> for every one.</param>
    internal static JsonObject Build(
        Workspace workspace, IReadOnlyList<DescribedStory> stories, IReadOnlyList<StoryPlace> everyone, string? story, string? language)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(stories);
        ArgumentNullException.ThrowIfNull(everyone);

        var numbers = Numbers(workspace.Config, everyone);

        var chosen = stories
            .Where(s => story is null || s.Steps.Slug == story)
            .Where(s => language is null || s.Steps.Languages.Contains(language))
            .OrderBy(s => s.Steps.Order)
            .ThenBy(s => s.Steps.Slug, StringComparer.Ordinal)
            .ToList();

        if (language is not null && chosen.Count == 0 && stories.Any(s => story is null || s.Steps.Slug == story))
            throw new CuelineException(
                $"No story{(story is null ? string.Empty : $" '{story}'")} is filmed in '{language}'. " +
                $"The languages are: {string.Join(", ", stories.SelectMany(s => s.Steps.Languages).Distinct().Order(StringComparer.Ordinal))}.");

        var listed = new JsonArray();

        foreach (var described in chosen)
        {
            // One story that cannot be placed — a line that is not in cueline.json — is said on that
            // story, and every other story is described all the same.
            try
            {
                listed.Add(Story(workspace, described, numbers.GetValueOrDefault(described.Steps.Slug), language));
            }
            catch (ProjectConfigException ex)
            {
                listed.Add(Unplaced(described, language, ex.Message));
            }
        }

        return new JsonObject
        {
            ["config"] = Config(workspace),
            ["stories"] = listed,
        };
    }

    /// <summary>
    /// Every story's number in its line, by slug, counted as the cut counts it (<see cref="StoryNumbering.InLines"/>):
    /// a story naming a line that does not exist is counted on its own, not a reason to describe nothing.
    /// </summary>
    private static IReadOnlyDictionary<string, string> Numbers(ProjectConfig config, IReadOnlyList<StoryPlace> everyone)
        => StoryNumbering.InLines(everyone.Select(s => new StoryEntry(s.Slug, s.Order, Line: s.Line)), config.Lines);

    /// <summary>
    /// A story whose film cannot be placed: what it says about itself, no steps or files, and why in
    /// <c>"problems"</c>. It has every key a placed story has, so the answer keeps one shape: the
    /// descriptions come from the story alone, and nothing was rendered for a film with no place.
    /// </summary>
    private static JsonObject Unplaced(DescribedStory described, string? language, string problem)
    {
        var steps = described.Steps;
        var languages = steps.Languages.Where(l => language is null || l == language).ToList();

        return new JsonObject
        {
            ["slug"] = steps.Slug,
            ["class"] = described.Class,
            ["type"] = described.Type,
            ["line"] = steps.Line,
            ["order"] = steps.Order,
            ["number"] = null,
            ["titles"] = Texts(languages, l => steps.Titles.GetValueOrDefault(l)),
            ["descriptions"] = Texts(languages, l => FilmDescription.Text(steps, l)),
            ["languages"] = new JsonArray([.. languages.Select(l => (JsonNode)JsonValue.Create(l))]),
            ["meta"] = Texts((steps.Meta ?? new Dictionary<string, string>()).Keys.Order(StringComparer.Ordinal), k => steps.Meta![k]),
            ["settings"] = Settings(steps.Settings),
            ["steps"] = new JsonArray(),
            ["files"] = new JsonObject(),
            ["measure"] = null,
            ["lastRender"] = null,
            ["problems"] = new JsonArray(problem),
        };
    }

    /// <summary>The same answer for a person: each film, where it is, and whether it is there yet.</summary>
    internal static void Summary(JsonObject described, TextWriter output)
    {
        var paths = described["config"]!["paths"]!;

        output.WriteLine($"project    {paths["root"]}");
        output.WriteLine($"films      {paths["films"]}  ({paths["film"]})");

        var stories = described["stories"]!.AsArray();

        if (stories.Count == 0)
            output.WriteLine("No stories.");

        foreach (var story in stories.Select(s => s!))
        {
            var line = story["line"] is { } named ? $"  line {named}" : string.Empty;
            var number = story["number"] is { } numbered ? $"{numbered}  " : string.Empty;

            output.WriteLine();
            output.WriteLine($"{number}{story["slug"]}{line}  ·  {story["steps"]!.AsArray().Count} steps");

            foreach (var problem in story["problems"]?.AsArray() ?? [])
                output.WriteLine($"  problem: {problem}");

            foreach (var (language, file) in story["files"]!.AsObject())
                SummaryOf(story, language, file!, output);
        }
    }

    /// <summary>One language of a story: its title, description, film and variants.</summary>
    private static void SummaryOf(JsonNode story, string language, JsonNode file, TextWriter output)
    {
        var title = story["titles"]![language]?.GetValue<string>() ?? string.Empty;
        var there = file["exists"]!["film"]!.GetValue<bool>() ? "rendered" : "not rendered yet";

        output.WriteLine($"  {language,-4} {title}");

        if (story["descriptions"]?[language]?.GetValue<string>() is { } description)
            output.WriteLine($"       {description}");

        output.WriteLine($"       {file["film"]}  ({there})");

        foreach (var (variant, cut) in file["variants"]!.AsObject())
            output.WriteLine($"       variant {variant}: {cut}");
    }
}

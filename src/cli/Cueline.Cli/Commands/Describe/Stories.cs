using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>
/// Lists what a built assembly would publish, and under what identifiers.
/// <para>
/// Worth running after renaming a class. Identifiers come from class names, so a rename moves the
/// film — and this is where that shows up, rather than in a broken link somebody sends you.
/// </para>
/// </summary>
internal static class Stories
{
    /// <inheritdoc cref="Stories"/>
    public static int Run(string assemblyPath) => Run(assemblyPath, Console.Out);

    /// <summary>
    /// The list, then what is wrong with the stories against <c>cueline.json</c> — the build-time
    /// analyzer's checks (CUE001–CUE021), for a build that ran without it — and 1 when anything is.
    /// </summary>
    /// <param name="assemblyPath">The built test assembly.</param>
    /// <param name="output">Where to write.</param>
    public static int Run(string assemblyPath, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var full = Path.GetFullPath(assemblyPath);
        var root = ProjectRoot.Find(Path.GetDirectoryName(full)!);
        var config = root is null ? new ProjectConfig() : ProjectConfig.Load(root);
        var stories = StoryAssembly.Open(full).Stories(config);

        if (stories.Count == 0)
        {
            output.WriteLine("No stories here. A story is a class with a Story() method returning steps.");

            return 1;
        }

        foreach (var story in Ordered(stories).Select(s => s.Story))
        {
            var numbered = story.Steps.Count(s => s.Number is not null);
            var chapters = story.Steps.Count(s => story.Languages.Any(l => s.Step.ChapterFor(l) is not null));

            output.WriteLine($"{story.Slug}");
            output.WriteLine($"  {story.TitleFor(story.Languages is [var first, ..] ? first : "en")}");
            output.WriteLine(
                $"  {numbered} steps · {chapters} chapters · {string.Join(", ", story.Languages)}");
        }

        // Checked against what each story says itself — not with the defaults filled in, which are
        // the file's to get right (CUE005), not every story's.
        var problems = StoryProblems.For(config, stories.Values.Select(found =>
        {
            var said = StoryReader.Read(found.Type);

            return new CheckedStory(said.Slug, said.Line, said.Order, said.Meta);
        }));

        StoryProblems.Write(problems, output);

        return problems.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// The same list as JSON, for a program rather than a person: <c>cueline stories &lt;assembly&gt; --json</c>.
    /// <para>
    /// What <c>cueline mcp</c> reads, in a process of its own: the assembly is loaded to be read, and a
    /// server that loaded it would hold the file open while the agent it serves rebuilds it.
    /// </para>
    /// </summary>
    /// <param name="assemblyPath">The built test assembly.</param>
    /// <param name="output">Where to write it.</param>
    public static int RunJson(string assemblyPath, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        // Reading the stories runs the project's code — a static constructor, a Story() method — and
        // whatever that prints must not land in the JSON. It goes to the error stream meanwhile.
        var console = Console.Out;
        List<ListedStory> listed;

        Console.SetOut(Console.Error);

        try
        {
            listed = [.. Ordered(StoryAssembly.Open(assemblyPath).Stories()).Select(found => Describe(found))];
        }
        finally
        {
            Console.SetOut(console);
        }

        output.WriteLine(Json.ToText(listed));

        return 0;
    }

    /// <summary>One story as <c>--json</c> lists it.</summary>
    internal static ListedStory Describe(FoundStory found)
    {
        var story = found.Story;

        return new ListedStory(
            story.Slug,
            found.Type.FullName ?? found.Type.Name,
            found.Type.Name,
            story.Languages.ToDictionary(l => l, story.TitleFor, StringComparer.Ordinal),
            story.Languages,
            story.PerLanguage,
            story.Order,
            story.Steps.Count(s => s.Number is not null),
            [.. story.Steps
                .Where(s => s.Number is not null && story.Languages.Any(l => s.Step.ChapterFor(l) is not null))
                .Select(s => new ListedChapter(
                    s.Number!.Value,
                    story.Languages
                        .Where(l => s.Step.ChapterFor(l) is not null)
                        .ToDictionary(l => l, l => s.Step.ChapterFor(l)!, StringComparer.Ordinal)))]);
    }

    private static IEnumerable<FoundStory> Ordered(IReadOnlyDictionary<string, FoundStory> stories)
        => stories.Values
            .OrderBy(s => s.Story.Order)
            .ThenBy(s => s.Story.Slug, StringComparer.Ordinal);

    /// <summary>
    /// Lists the stories of a project played through <c>"test.command"</c>: its tests are asked for them
    /// on a listing run, and write <c>stories.json</c>.
    /// </summary>
    /// <param name="from">Where the command was run: the project is found by walking up from here.</param>
    public static async Task<int> RunContractAsync(string from)
    {
        var workspace = Workspace.ForProject(from);
        var listed = await ContractRunner.ListAsync(workspace);

        if (listed.Stories.Count == 0)
        {
            Console.WriteLine("No stories here: the tests listed none in stories.json.");

            return 1;
        }

        // A story with no place in the series comes after those with one.
        foreach (var story in listed.Stories.OrderBy(s => s.Order ?? int.MaxValue).ThenBy(s => s.Slug, StringComparer.Ordinal))
        {
            Console.WriteLine(story.Slug);

            if (story.Title is { Length: > 0 } title)
                Console.WriteLine($"  {title}");
        }

        // The analyzer does not see tests in another language, so what it would say is said here.
        var problems = StoryProblems.For(workspace.Config, listed.Stories.Select(s => new CheckedStory(
            s.Slug, s.Line, s.Order ?? 0, s.Meta ?? new Dictionary<string, string>())));

        StoryProblems.Write(problems, Console.Out);

        return problems.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// <c>cueline stories --json</c> for a project played through <c>"test.command"</c>: the tests list
    /// their stories, then describe each, and the same document a .NET assembly gives is written —
    /// without a class, which a story in TypeScript does not have. The tests' own output goes to the
    /// error stream, so the JSON stays readable.
    /// </summary>
    /// <param name="from">Where the command was run: the project is found by walking up from here.</param>
    /// <param name="output">Where the JSON goes.</param>
    public static async Task<int> RunContractJsonAsync(string from, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var workspace = Workspace.ForProject(from);
        var (listed, described) = await ContractRunner.DescribeAsync(workspace, story: null, Console.Error);
        var order = listed.Stories.ToDictionary(s => s.Slug, s => s.Order ?? int.MaxValue, StringComparer.Ordinal);

        output.WriteLine(Json.ToText(described
            .OrderBy(d => order.GetValueOrDefault(d.Slug, int.MaxValue))
            .ThenBy(d => d.Slug, StringComparer.Ordinal)
            .Select(Describe)
            .ToList()));

        return 0;
    }

    /// <summary>A story as its tests described it in <c>steps.json</c>, listed as an assembly's would be.</summary>
    internal static ListedStory Describe(StepsDocument story)
    {
        ArgumentNullException.ThrowIfNull(story);

        var numbered = story.Steps.Where(s => s.N is not null).ToList();

        return new ListedStory(
            story.Slug,
            null,
            null,
            story.Titles,
            story.Languages,
            story.PerLanguage,
            story.Order,
            numbered.Count,
            [.. numbered
                .Select(s => (Step: s.N!.Value, Titles: (s.Lines ?? new Dictionary<string, LineEntry>())
                    .Where(l => l.Value.Chapter is not null)
                    .ToDictionary(l => l.Key, l => l.Value.Chapter!, StringComparer.Ordinal)))
                .Where(c => c.Titles.Count > 0)
                .Select(c => new ListedChapter(c.Step, c.Titles))]);
    }
}

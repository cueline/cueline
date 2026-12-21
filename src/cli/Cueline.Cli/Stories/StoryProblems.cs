using Cueline.Artifacts;

namespace Cueline.Cli;

/// <summary>
/// What the build-time analyzer says about a project's stories, said by the command line instead —
/// for stories it does not see (tests in another language, a build with the analyzer off). The
/// checks are <see cref="StoryChecks"/>, the analyzer's own, so the codes and the words are the same.
/// </summary>
internal static class StoryProblems
{
    /// <summary>
    /// What is wrong with the <c>"meta"</c> declarations themselves (CUE005): the file's, and each
    /// line's as it lays its own over them. Said once each.
    /// </summary>
    public static IReadOnlyList<StoryProblem> Declarations(ProjectConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var problems = new List<StoryProblem>();
        var said = new HashSet<string>(StringComparer.Ordinal);

        foreach (var line in new string?[] { null }.Concat(config.Lines.Keys.Order(StringComparer.Ordinal)))
        {
            foreach (var problem in StoryChecks.Declarations(MetaDeclarations.For(config, line), line))
            {
                if (said.Add(problem.Message.Replace($" for line \"{line}\"", string.Empty, StringComparison.Ordinal)))
                    problems.Add(problem);
            }
        }

        return problems;
    }

    /// <summary>
    /// Everything wrong with the stories: a line that does not exist (CUE020), meta against its line's
    /// declarations (CUE001–CUE004), two stories of one line with one Order (CUE021, when the Order
    /// numbers the films), and the declarations themselves (CUE005).
    /// </summary>
    public static IReadOnlyList<StoryProblem> For(ProjectConfig config, IEnumerable<CheckedStory> stories)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(stories);

        var problems = new List<StoryProblem>(Declarations(config));
        var ordered = new List<OrderedStory>();
        string? defaultLine;

        try
        {
            defaultLine = FilmLines.Default(config);
        }
        catch (ProjectConfigException)
        {
            // Two lines marked default: cueline doctor says so. No story is placed in either.
            defaultLine = null;
        }

        foreach (var story in stories.OrderBy(s => s.Slug, StringComparer.Ordinal))
        {
            if (StoryChecks.Line(story.Slug, story.Line, config.Lines.Keys) is { } unknown)
            {
                problems.Add(unknown);
                continue;
            }

            var line = string.IsNullOrWhiteSpace(story.Line) ? defaultLine : story.Line;

            problems.AddRange(StoryChecks.Meta(story.Slug, story.Meta, MetaDeclarations.For(config, line), line));
            ordered.Add(new OrderedStory(story.Slug, line, story.Order));
        }

        if (Numbered(config))
            problems.AddRange(StoryChecks.Orders(ordered));

        return problems;
    }

    /// <summary>Writes the problems, one per line, and how many there are; nothing when there are none.</summary>
    public static void Write(IReadOnlyList<StoryProblem> problems, TextWriter output)
    {
        if (problems.Count == 0)
            return;

        output.WriteLine();

        foreach (var problem in problems)
            output.WriteLine($"error {problem}");

        output.WriteLine($"{problems.Count} problem(s) with the stories against cueline.json.");
    }

    /// <summary>
    /// Whether a story's Order numbers its film: the project has lines, or its <c>paths.film</c> has
    /// <c>{number}</c>. (A line's own <c>paths.film</c> needs lines, so lines already answer it.)
    /// </summary>
    private static bool Numbered(ProjectConfig config)
        => config.Lines.Count > 0 || config.Paths.Film?.Contains("{number}", StringComparison.OrdinalIgnoreCase) == true;
}

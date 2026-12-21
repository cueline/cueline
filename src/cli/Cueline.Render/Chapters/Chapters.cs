using System.Globalization;
using System.Text;

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// The chapters a film carries inside its own file, so a player can list them and jump between them.
/// <para>
/// Taken from the same <c>Step.Chapter</c> calls that head the written guide. A chapter starts
/// where its step starts to speak, which is where the viewer hears the part begin; a step with
/// nothing to say starts where its still picture is taken.
/// </para>
/// </summary>
internal static class Chapters
{
    /// <summary>The chapters of one language's film, in order, the first one from the very start.</summary>
    public static IReadOnlyList<FilmChapter> For(FilmPlan plan, StepsDocument steps, string language)
    {
        var chapters = Starts(plan, steps, language).Select(c => new FilmChapter(c.Title, c.StartMs)).ToList();

        // Players treat the stretch before the first chapter as belonging to no chapter at all, so
        // the first one is moved to the start — over the title card, if there is one.
        if (chapters.Count > 0)
            chapters[0] = chapters[0] with { StartMs = 0 };

        return chapters;
    }

    /// <summary>
    /// Every chapter of one language's film with the step that opens it and where it really starts,
    /// in order — the first one where it is, not moved to the start. What an agenda is made from.
    /// </summary>
    public static IReadOnlyList<(int Step, string Title, int StartMs)> Starts(FilmPlan plan, StepsDocument steps, string language)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(steps);

        var chapters = new List<(int Step, string Title, int StartMs)>();

        foreach (var step in steps.Steps)
        {
            if (step.N is not { } n || step.Lines?.GetValueOrDefault(language)?.Chapter is not { } title
                || string.IsNullOrWhiteSpace(title))
                continue;

            // A step cut out of the film entirely has no moment to point at.
            if (StepStart(plan, n) is not { } at)
                continue;

            chapters.Add((n, title, at));
        }

        // Stable, so two chapters opened at one moment keep the story's order.
        return [.. chapters.OrderBy(c => c.StartMs)];
    }

    /// <summary>
    /// Where one step starts in the finished film — where it starts to speak, or, for a step with
    /// nothing to say, where its still picture is taken — or <c>null</c> when the cut left it out.
    /// The same moment its chapter starts at, so a link to a step and its chapter agree.
    /// </summary>
    public static int? StepStart(FilmPlan plan, int n)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return plan.Clips.Where(c => c.N == n).Select(c => (int?)c.AtMs).Min()
            ?? plan.Frames.FirstOrDefault(f => f.N == n)?.AtMs;
    }

    /// <summary>
    /// The chapters as an ffmpeg metadata file (<c>;FFMETADATA1</c>), each one ending where the next
    /// begins and the last one with the film.
    /// </summary>
    public static string Metadata(IReadOnlyList<FilmChapter> chapters, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(chapters);

        var file = new StringBuilder(";FFMETADATA1\n");

        for (var i = 0; i < chapters.Count; i++)
        {
            var end = i + 1 < chapters.Count ? chapters[i + 1].StartMs : durationMs;

            file.Append("\n[CHAPTER]\nTIMEBASE=1/1000\n")
                .Append("START=").Append(chapters[i].StartMs.ToString(CultureInfo.InvariantCulture)).Append('\n')
                .Append("END=").Append(Math.Max(end, chapters[i].StartMs).ToString(CultureInfo.InvariantCulture)).Append('\n')
                .Append("title=").Append(Escape(chapters[i].Title)).Append('\n');
        }

        return file.ToString();
    }

    /// <summary>
    /// The characters the metadata format gives a meaning to, taken literally. Unescaped, a title
    /// with an equals sign or a semicolon in it is read as something else, or not at all.
    /// </summary>
    private static string Escape(string value)
    {
        var escaped = new StringBuilder(value.Length);

        foreach (var c in value)
        {
            if (c is '=' or ';' or '#' or '\\' or '\n')
                escaped.Append('\\');

            escaped.Append(c);
        }

        return escaped.ToString();
    }
}

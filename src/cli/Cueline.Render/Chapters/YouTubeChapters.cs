using System.Globalization;
using System.Text;

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// The film's chapters as a YouTube description wants them — one line each, <c>00:00 Intro</c> — written
/// beside the film so they can be pasted as they are.
/// <para>
/// The same chapters the film carries inside its own file, so the two never disagree. YouTube only
/// turns the lines into chapters when they follow its rules: the first at <c>00:00</c>, at least three,
/// each at least ten seconds long. The first is always at the start here; the other two are checked and
/// reported, never enforced — a film is not worse for having two chapters, it just gets no chapter bar
/// on YouTube, and that is worth saying rather than failing a render over.
/// </para>
/// </summary>
internal static class YouTubeChapters
{
    /// <summary>What the file's name ends in, after <c>&lt;slug&gt;-&lt;language&gt;</c>.</summary>
    public const string Extension = FilmFile.Chapters;

    /// <summary>The fewest chapters YouTube shows as chapters.</summary>
    public const int MinimumCount = 3;

    /// <summary>The shortest chapter YouTube accepts.</summary>
    public const int MinimumMs = 10_000;

    /// <summary>
    /// The lines, in order, each a timestamp and a title. Timestamps are whole seconds, rounded down as
    /// YouTube reads them, and carry hours only when the film is an hour long or more.
    /// </summary>
    public static string Text(IReadOnlyList<FilmChapter> chapters, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(chapters);

        var hours = durationMs >= 3_600_000;
        var text = new StringBuilder();

        for (var i = 0; i < chapters.Count; i++)
        {
            // The first is at the start whatever the plan said: YouTube ignores a list that is not.
            var at = i == 0 ? 0 : chapters[i].StartMs;

            text.Append(CueTimes.Clock(at, hours)).Append(' ').Append(Whitespace.Collapse(chapters[i].Title)).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// Where the chapters break YouTube's rules, as sentences for the render's report; empty when they
    /// follow them.
    /// </summary>
    public static IReadOnlyList<string> Problems(IReadOnlyList<FilmChapter> chapters, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(chapters);

        var problems = new List<string>();

        if (chapters.Count < MinimumCount)
            problems.Add(
                $"{chapters.Count} chapter(s); YouTube shows chapters only when there are at least {MinimumCount}.");

        // Measured the way YouTube reads the file: from whole seconds, rounded down.
        static int Whole(int ms) => ms / 1000 * 1000;

        for (var i = 0; i < chapters.Count; i++)
        {
            var start = i == 0 ? 0 : Whole(chapters[i].StartMs);
            var end = i + 1 < chapters.Count ? Whole(chapters[i + 1].StartMs) : durationMs;
            var length = end - start;

            if (length < MinimumMs)
                problems.Add(
                    $"\"{chapters[i].Title}\" lasts {(length / 1000.0).ToString("0.#", CultureInfo.InvariantCulture)} s; " +
                    $"YouTube wants every chapter to last at least {MinimumMs / 1000} s.");
        }

        return problems;
    }

    /// <summary>Writes the file and returns where it landed.</summary>
    public static string Write(IReadOnlyList<FilmChapter> chapters, int durationMs, string outputPath)
        => TextFile.Write(outputPath, Text(chapters, durationMs));
}

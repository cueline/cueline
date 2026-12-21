using System.Globalization;
using System.Text;

using Cueline.Artifacts;

namespace Cueline.Render;

internal sealed partial class Guide
{
    /// <summary>
    /// The page alone, exactly as <see cref="WriteAsync(FilmPlan, StepsDocument, string, string, string, bool, CancellationToken)"/>
    /// writes it, without touching the film.
    /// <para>
    /// The pictures are named by the plan, not by what extraction happened to produce, so the page
    /// can be written — and compared against a pattern — on a machine with no ffmpeg at all. That
    /// is what lets <c>test/conformance/</c> hold the page as an expected result.
    /// </para>
    /// </summary>
    public static string Page(FilmPlan plan, StepsDocument steps, string language)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(steps);

        return Page(From(plan), steps, language);
    }

    private static string Page(IReadOnlyList<GuideStep> order, StepsDocument steps, string language)
    {
        var page = new StringBuilder();

        page.Append("# ").Append(steps.Titles.GetValueOrDefault(language, steps.Slug)).Append('\n');

        // The words come from the story, not from the audio. A written page has no business
        // depending on whether anybody has been paid to read it out — and a project that only ever
        // wants the page should never need a speech engine at all.
        foreach (var (frame, chapter, paragraphs, written) in Walk(order, steps, language))
        {
            if (chapter is not null)
                page.Append("\n## ").Append(chapter).Append('\n');

            if (paragraphs.Count == 0)
                continue;

            page.Append("\n**").Append(written.ToString(CultureInfo.InvariantCulture)).Append(".** ")
                .Append(string.Join("\n\n", paragraphs)).Append('\n');

            if (frame.Pictures is not { } picture)
                continue;

            page.Append("\n![](").Append(picture.Screen).Append(")\n");

            // The control on its own, under the screen it is on. A reader hunting for one button
            // among forty needs to be shown the button; the screen tells them where to look for it.
            // Neither picture does both jobs.
            if (picture.Control is { } control)
                page.Append("\n![](").Append(control).Append(")\n");
        }

        return page.ToString();
    }

    /// <summary>
    /// The page's steps in order: the chapter each opens, its paragraphs in the language, and its
    /// number — counted over the steps with words only, the same way on every page made from the
    /// story, so "step 4" means one thing in all of them.
    /// </summary>
    private static IEnumerable<(GuideStep Frame, string? Chapter, IReadOnlyList<string> Paragraphs, int Number)> Walk(
        IReadOnlyList<GuideStep> order, StepsDocument steps, string language)
    {
        var number = 0;

        foreach (var frame in order)
        {
            var line = steps.Steps.FirstOrDefault(s => s.N == frame.N)?.Lines?.GetValueOrDefault(language);
            var paragraphs = line?.Cues ?? [];

            if (paragraphs.Count > 0)
                number++;

            yield return (frame, string.IsNullOrWhiteSpace(line?.Chapter) ? null : line.Chapter, paragraphs, number);
        }
    }
}

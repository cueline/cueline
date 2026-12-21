using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>
/// The windows that came up over a desktop recording and were let be, because the project's frame
/// guard only warns (<c>"desktop": { "frameGuard": "warn" }</c>) — said by the render, where somebody
/// is about to watch the film, with when each appeared and which step was playing.
/// </summary>
internal static class Intrusions
{
    /// <summary>One warning per window, ready to print; none when nothing came up.</summary>
    public static IReadOnlyList<string> Warnings(TimelineDocument timeline, StorySlug slug, Language language)
    {
        ArgumentNullException.ThrowIfNull(timeline);

        var lines = new List<string>();

        foreach (var take in timeline.Takes)
        {
            foreach (var seen in take.Intrusions ?? [])
            {
                var intrusion = new Intrusion(TimeSpan.FromMilliseconds(seen.AtMs), seen.Window, seen.Process, seen.Notification == true, take.N);
                var cut = take.Cuts.Any(c => seen.AtMs >= c.FromMs && seen.AtMs < c.ToMs);
                var step = take.Steps.FirstOrDefault(s => seen.AtMs >= s.StartMs && seen.AtMs < s.EndMs);
                var where = cut
                    ? "during a stretch cut out of the film, so it is in the film only if it stayed"
                    : step is not null
                        ? $"during step {step.N}, so it is probably in the film"
                        : "between steps, so it may be in the film";

                lines.Add($"WARNING: {intrusion.Describe()} ({slug}, {language}), {where}. Kept anyway, because \"desktop.frameGuard\" is \"warn\".");
            }
        }

        return lines;
    }
}

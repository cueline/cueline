using Cueline.Artifacts;

namespace Cueline.Render;

internal sealed partial record FilmPlan
{
    /// <summary>
    /// Where a step begins and ends in the finished film, or <c>null</c> where it is not in the film.
    /// </summary>
    private static (int? From, int? To) Span(Clock clock, int take, TimelineStepEntry step)
    {
        if (clock.Clip(step.N) is { } clip)
            return (clip.AtMs, clip.AtMs + clip.Ms);

        if (clock.At(take, step.StartMs) is not { } from)
            return (null, null);

        // The end is exclusive, so it is looked up a millisecond inside the step — the step's last
        // moment can be the last moment of a stretch, which belongs to nothing.
        var to = clock.At(take, Math.Max(step.StartMs, step.EndMs - 1)) is { } last
            ? last + 1
            : from + (step.EndMs - step.StartMs);

        return (from, to);
    }

    /// <summary>
    /// Moves a take's timestamps by however far its clock and its file disagree.
    /// <para>
    /// The two do not start together, and not by a little: Playwright's recorder begins seconds
    /// after it is asked to. Both ends of the clapperboard give the same instant — the recorder
    /// wrote down when it took the card away, and the renderer found the last frame still showing
    /// it — so the gap is the difference between two readings of one moment. Measured, not inferred.
    /// </para>
    /// <para>
    /// Not inferred by subtracting the file's declared length from the moment recording stopped:
    /// that length overstates itself by about a second of motionless tail, so the answer would be
    /// short by most of a step and every still picture would land early.
    /// </para>
    /// <para>
    /// The gap runs either way. A recorder that was already running has its file ahead of the clock,
    /// and leaving that take alone put the first step inside the card: a third of a second of magenta
    /// at the head of the film.
    /// </para>
    /// <para>
    /// A take whose card was not found is left alone, which is also the right answer for the tests
    /// that check this arithmetic without producing a film.
    /// </para>
    /// </summary>
    private static TimelineTakeEntry Align(
        TimelineTakeEntry take,
        IReadOnlyDictionary<int, int>? slateFoundAtMs)
    {
        if (take.SlateEndedAtMs is not { } clapped
            || slateFoundAtMs is null
            || !slateFoundAtMs.TryGetValue(take.N, out var found))
            return take;

        var offset = clapped - found;

        if (offset == 0)
            return take;

        return take with
        {
            Steps = [.. take.Steps.Select(s => s with
            {
                StartMs = Math.Max(0, s.StartMs - offset),
                ActionEndMs = Math.Max(0, s.ActionEndMs - offset),
                EndMs = Math.Max(0, s.EndMs - offset),
            })],
            Cuts = [.. take.Cuts.Select(c => c with
            {
                FromMs = Math.Max(0, c.FromMs - offset),
                ToMs = Math.Max(0, c.ToMs - offset),
            })],
        };
    }

    /// <summary>
    /// How far after the clapperboard came down, in the file's own milliseconds, a take's film may
    /// begin at the earliest.
    /// <para>
    /// Without it the film begins exactly at the first step, and the first step begins exactly when
    /// the card came down — so the margin between the last magenta frame and the first frame of the
    /// film is whatever the run happened to leave, measured at 11 to 29 ms on real takes. Every error
    /// in lining the take up stacks against that: where the card is found, when the run's clock was
    /// read, how a variable-rate recording is resampled. Enough of them and the film opens on a
    /// flash of the card. Eighty is two frames and a half at thirty a second, more than all of those
    /// errors together, and still nothing anybody watching notices missing.
    /// </para>
    /// </summary>
    public const int SlateClearanceMs = 80;

    /// <summary>
    /// Where the clapperboard came down in a take's file, or <c>null</c> when it was not filmed or
    /// not found — in which case there is nothing to keep clear of.
    /// </summary>
    private static int? SlateGoneAt(TimelineTakeEntry take, IReadOnlyDictionary<int, int>? slateFoundAtMs)
        => take.SlateEndedAtMs is not null
            && slateFoundAtMs is not null
            && slateFoundAtMs.TryGetValue(take.N, out var found)
                ? found
                : null;

    /// <summary>
    /// Moves any step that would begin within <see cref="SlateClearanceMs"/> of the clapperboard to
    /// begin after it.
    /// <para>
    /// The steps inside the clearance move together, by the same amount, in order and keeping their
    /// lengths; the first step that began clear of the card absorbs the difference by starting
    /// later and ending where it always did. So the take's end does not move, and no two steps are
    /// ever squeezed onto one moment.
    /// </para>
    /// <para>
    /// The step itself is moved, not only the stretch of film cut for it. Everything else in the
    /// plan is looked up by the step's start — where its narration is spoken, which shot it is seen
    /// in, where its still picture is taken — so a film that began later than its first step would
    /// silently lose that step's sentence: it would point at a moment that is no longer in the film.
    /// </para>
    /// <para>
    /// Internal so the rule can be checked on its own, with the numbers measured on real takes.
    /// </para>
    /// </summary>
    /// <param name="steps">One take's steps, already lined up with its file.</param>
    /// <param name="slateGoneAtMs">Where the card came down in that file, or <c>null</c>.</param>
    internal static List<TimelineStepEntry> ClearOfSlate(
        IEnumerable<TimelineStepEntry> steps,
        int? slateGoneAtMs)
    {
        if (slateGoneAtMs is not { } gone)
            return [.. steps];

        var earliest = gone + SlateClearanceMs;
        var cleared = new List<TimelineStepEntry>();
        var floor = earliest;
        var settled = false;

        foreach (var s in steps)
        {
            if (settled || s.StartMs >= floor)
            {
                // Once one step needs no moving, none after it does: they all start later.
                settled = true;
                cleared.Add(s);
                continue;
            }

            if (s.StartMs >= earliest && s.EndMs > floor)
            {
                // The first step that began clear of the card takes up the difference: it starts
                // where the moved one before it now ends, and still ends where it always did.
                cleared.Add(s with { StartMs = floor, ActionEndMs = Math.Max(s.ActionEndMs, floor) });
                settled = true;
                continue;
            }

            // A step inside the clearance — or one too short to take up the difference — moves
            // whole, keeping its length. Moving every early step to the same start instead would
            // stack their narration on top of each other at the head of the film.
            var shift = floor - s.StartMs;
            var moved = s with
            {
                StartMs = s.StartMs + shift,
                ActionEndMs = s.ActionEndMs + shift,
                EndMs = s.EndMs + shift,
            };

            cleared.Add(moved);
            floor = moved.EndMs;
        }

        return cleared;
    }

    /// <summary>
    /// The stretches of one recording that survive: the span this take covers, less every span of
    /// off-camera work inside it.
    /// </summary>
    private static List<FilmSegment> Keep(int take, int from, int to, IReadOnlyList<TimelineCutEntry> cuts)
    {
        var segments = new List<FilmSegment>();
        var at = from;

        foreach (var cut in cuts.Where(c => c.ToMs > from && c.FromMs < to).OrderBy(c => c.FromMs))
        {
            if (cut.FromMs > at)
                segments.Add(new FilmSegment(take, at, Math.Min(cut.FromMs, to)));

            at = Math.Max(at, cut.ToMs);
        }

        if (at < to)
            segments.Add(new FilmSegment(take, at, to));

        return segments;
    }
}

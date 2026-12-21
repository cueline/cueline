using Cueline.Artifacts;

namespace Cueline.Render;

internal sealed partial record FilmPlan
{
    /// <summary>
    /// Where each step that touched something looked, as shares of the picture shown at that moment
    /// — the close-up, when the step is seen in one — and when, in the finished film.
    /// <para>
    /// A step whose start fell in a cut, a clip step, and a step that touched nothing have none: there
    /// is nothing of the screen to follow, and a camera with no new target stays where it was.
    /// </para>
    /// </summary>
    private static List<CameraTarget> Aim(
        IReadOnlyList<TakenStep> kept,
        Clock clock,
        IReadOnlyList<FilmSegment> segments,
        int pictureWidth,
        int pictureHeight)
    {
        var targets = new List<CameraTarget>();

        if (pictureWidth <= 0 || pictureHeight <= 0)
            return targets;

        foreach (var (take, step) in kept)
        {
            if (step.Marks is not { Count: > 0 } marks || clock.Clip(step.N) is not null)
                continue;

            // A step whose start was cut (waiting taken out) still acted on camera: it is aimed at from
            // the first moment of it that is in the film.
            var shown = segments.FirstOrDefault(s => s.Clip is null && s.Take == take && s.ToMs > step.StartMs && s.FromMs < step.EndMs);

            if (shown is null || clock.At(take, Math.Max(step.StartMs, shown.FromMs)) is not { } from)
                continue;

            // The end is exclusive, as everywhere here: looked up where it is, or a millisecond inside.
            var acted = clock.At(take, step.ActionEndMs) ?? (clock.At(take, Math.Max(step.StartMs, step.ActionEndMs - 1)) + 1) ?? from;
            var shot = shown.Shot ?? new Framing(0, 0, pictureWidth, pictureHeight);

            var boxes = marks
                .Select(m => new ControlBox(
                    (m.X - shot.X) / (double)shot.Width,
                    (m.Y - shot.Y) / (double)shot.Height,
                    m.W / (double)shot.Width,
                    m.H / (double)shot.Height))
                .ToList();

            targets.Add(new CameraTarget(step.N, from, Math.Max(from, acted), boxes, shot.Width / (double)shot.Height));
        }

        return targets;
    }

    /// <summary>
    /// Splits the stretches so that each is seen in one shot.
    /// <para>
    /// A step that asked for a close-up is framed on what it touched; everything else is seen whole.
    /// A stretch covering both therefore becomes two, and the join between them is a cut — which is
    /// what cutting to a close-up is.
    /// </para>
    /// <para>
    /// Anything outside a step keeps the shot of the step before it, so the frame does not flick
    /// back to wide for the beat between two close-ups.
    /// </para>
    /// </summary>
    private static List<FilmSegment> Shots(
        List<FilmSegment> segments,
        IReadOnlyList<TakenStep> kept,
        StepsDocument steps,
        int pictureWidth,
        int pictureHeight)
    {
        var closesUp = steps.Steps
            .Where(s => s.N is not null && s.CloseUp == true)
            .Select(s => s.N!.Value)
            .ToHashSet();

        if (closesUp.Count == 0)
            return segments;

        var shots = new List<(int Take, int FromMs, Framing? Shot)>();

        foreach (var (take, step) in kept)
        {
            var shot = closesUp.Contains(step.N)
                ? Framing.For(step.Marks, pictureWidth, pictureHeight)
                : null;

            shots.Add((take, step.StartMs, shot));
        }

        var split = new List<FilmSegment>();

        foreach (var segment in segments)
        {
            // A clip is its own picture, seen whole: there is nothing of the screen in it to close in on.
            if (segment.Clip is not null)
            {
                split.Add(segment);
                continue;
            }

            var at = segment.FromMs;

            // Where the shot changes inside this stretch. The step a moment belongs to is the last
            // one that started before it, which is why these are read as boundaries rather than as
            // spans: the gap between two steps belongs to the earlier one.
            var boundaries = shots
                .Where(s => s.Take == segment.Take && s.FromMs > segment.FromMs && s.FromMs < segment.ToMs)
                .Select(s => s.FromMs)
                .Distinct()
                .Order();

            foreach (var boundary in boundaries)
            {
                if (ShotAt(shots, segment.Take, at) == ShotAt(shots, segment.Take, boundary))
                    continue;

                // Built from `at` rather than from the stretch it came out of. Written as
                // `segment with { ToMs = boundary }`, the second piece and every one after it kept
                // the original beginning — so a stretch split twice covered its own middle twice,
                // and the film came out seconds longer than the run that made it.
                split.Add(new FilmSegment(segment.Take, at, boundary, ShotAt(shots, segment.Take, at)));

                at = boundary;
            }

            split.Add(new FilmSegment(segment.Take, at, segment.ToMs, ShotAt(shots, segment.Take, at)));
        }

        return split;
    }

    /// <summary>The shot in force at a moment: the one belonging to the last step that began.</summary>
    private static Framing? ShotAt(
        List<(int Take, int FromMs, Framing? Shot)> shots,
        int take,
        int atMs)
    {
        Framing? shot = null;

        foreach (var (shotTake, from, framing) in shots)
        {
            if (shotTake == take && from <= atMs)
                shot = framing;
        }

        return shot;
    }
}

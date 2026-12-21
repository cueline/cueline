namespace Cueline.Render;

/// <summary>
/// Looks at the finished film for motion that jerks: the same picture shown twice in the middle of
/// something moving.
/// <para>
/// Two faults look like that, and both were in films before anyone looked for them. A take recorded
/// at one rate and cut at another has the cut repeat frames on a beat — 25 a second cut to 30 repeats
/// every sixth, so a dot travelling a diagram stutters five times a second (<see cref="Stutters"/>).
/// And a browser too busy to paint holds one picture for a moment while everything around it moves
/// (<see cref="Freezes"/>). Neither shows in a still, and both are plain to a viewer.
/// </para>
/// <para>
/// Only the recorded stretches are looked at: the title card, the end slate and spliced clips are not
/// a take. And only motion is judged. Every frame is averaged down to a small grey grid and compared
/// with the one before; a frame moved when some cell changed by more than the encoder's own noise. A
/// still picture — a board that is only read — has no moving frames, so nothing in it can be a
/// repeat. Reading the film this small costs one decode, seconds for a film of minutes.
/// </para>
/// </summary>
internal sealed class SmoothnessCheck(string command = FfmpegCommands.Ffmpeg)
{
    /// <summary>
    /// The grid each frame is averaged down to. A cell of a 1080p picture is 15 pixels square, so a
    /// dot of a dozen pixels moving by one or two still changes its cell well past the noise.
    /// </summary>
    internal const int Columns = 128;

    /// <summary>See <see cref="Columns"/>.</summary>
    internal const int Rows = 72;

    /// <summary>
    /// How much one cell has to change, out of 255, for the frame to count as moved. A repeated frame
    /// comes back from the encoder one or two levels off the one before; anything that moves, more.
    /// </summary>
    internal const int MovedBy = 3;

    /// <summary>
    /// How much the frames either side of a repeat or a freeze have to change for it to be judged:
    /// clearly moving, twice the noise. An animation slowing to turn round passes through frames that
    /// hardly change, and that is not a repeat.
    /// </summary>
    internal const int ClearlyMovedBy = 2 * MovedBy;

    /// <summary>
    /// How long one picture may stay up in the middle of motion before it counts as a freeze: four
    /// frames at 30 a second.
    /// </summary>
    internal const int FreezeOverMs = 120;

    /// <summary>
    /// How long a held picture may be and still count as a freeze. Longer is the picture standing still
    /// on purpose — a board between two animations — not a browser that fell behind.
    /// </summary>
    internal const int FreezeUpToMs = 1000;

    /// <summary>How much of the film each side of a held picture is looked at to tell whether it was moving.</summary>
    internal const int AroundMs = 500;

    /// <summary>
    /// How much of the film each side of a held picture has to be moving for it to count as a freeze:
    /// motion that runs on, not a cursor that arrives and rests.
    /// </summary>
    internal const double MovingShare = 0.9;

    /// <summary>How many repeats, evenly spaced, make a beat rather than a coincidence.</summary>
    internal const int BeatRepeats = 4;

    /// <summary>Reads the film and judges every recorded stretch of it.</summary>
    /// <param name="filmPath">The finished film.</param>
    /// <param name="plan">The plan it was cut from, for where the recorded stretches are.</param>
    /// <param name="fps">The film's frame rate — steady, because the cutter makes it so.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <exception cref="RenderException">When the film could not be read where it should be.</exception>
    public async Task<SmoothnessReport> CheckAsync(
        string filmPath,
        FilmPlan plan,
        int fps,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);

        var stutters = new List<Stutter>();
        var freezes = new List<Freeze>();
        var frames = 0;
        var moving = 0;
        var film = new FilmFrames(command, filmPath, Columns, Rows, colour: false);

        foreach (var (fromMs, toMs) in Windows(plan))
        {
            var changes = new List<int>();
            byte[]? previous = null;

            var read = await film.ReadAsync(
                fromMs,
                toMs,
                fps,
                "to check that it runs smoothly",
                picture =>
                {
                    changes.Add(previous is null ? 0 : Change(previous, picture.Span));
                    previous ??= new byte[picture.Length];
                    picture.Span.CopyTo(previous);
                },
                cancellationToken);

            frames += read;
            moving += changes.Count(c => c >= MovedBy);

            stutters.AddRange(Stutters(changes, fps).Select(s => s with
            {
                FromMs = fromMs + At(s.FromMs, fps),
                ToMs = fromMs + At(s.ToMs, fps),
            }));
            freezes.AddRange(Freezes(changes, fps).Select(f => f with { AtMs = fromMs + At(f.AtMs, fps) }));
        }

        return new SmoothnessReport(frames, moving, stutters, freezes);
    }

    /// <summary>
    /// The recorded stretches of the finished film: every run of take segments, between the title
    /// card and the end slate, with spliced clips left out.
    /// </summary>
    internal static List<(int FromMs, int ToMs)> Windows(FilmPlan plan)
    {
        var windows = new List<(int, int)>();
        var leadIn = plan.LeadInMs;
        var at = leadIn;
        int? from = null;

        foreach (var segment in plan.Segments)
        {
            if (segment.Clip is not null)
            {
                if (from is { } start && at > start)
                    windows.Add((start, at));

                from = null;
            }
            else
            {
                from ??= at;
            }

            at += segment.DurationMs;
        }

        if (from is { } last && at > last)
            windows.Add((last, at));

        return windows;
    }

    /// <summary>
    /// How much <paramref name="picture"/> differs from <paramref name="before"/>: the most any one
    /// cell changed. The frame moved when that is at least <see cref="MovedBy"/>.
    /// </summary>
    internal static int Change(ReadOnlySpan<byte> before, ReadOnlySpan<byte> picture)
    {
        var cells = Math.Min(before.Length, picture.Length);
        var most = 0;

        for (var i = 0; i < cells; i++)
            most = Math.Max(most, Math.Abs(before[i] - picture[i]));

        return most;
    }

    /// <summary>
    /// Repeats on a beat: single frames that show the picture before while the frames around them
    /// clearly move (<see cref="ClearlyMovedBy"/>), at least <see cref="BeatRepeats"/> of them in a row, evenly spaced (give or take a frame)
    /// and at least two a second, with motion in every frame between. That is what a cut makes of a
    /// recording at another rate; a busy browser repeats at random, and a slowing animation stops
    /// moving for good.
    /// </summary>
    /// <param name="changes">For each frame, how much it differs from the one before (<see cref="Change"/>).</param>
    /// <param name="fps">The film's frame rate.</param>
    /// <returns>Each beat, with <see cref="Stutter.FromMs"/> and <see cref="Stutter.ToMs"/> as frame numbers.</returns>
    internal static List<Stutter> Stutters(IReadOnlyList<int> changes, int fps)
    {
        var found = new List<Stutter>();
        var run = new List<int>();

        for (var i = 1; i + 1 < changes.Count; i++)
        {
            if (changes[i] >= MovedBy || changes[i - 1] < ClearlyMovedBy || changes[i + 1] < ClearlyMovedBy)
                continue;

            if (run.Count > 0 && !Continues(run, i))
            {
                Close();
                run.Clear();
            }

            run.Add(i);
        }

        Close();

        return found;

        bool Continues(List<int> beat, int next)
        {
            var gap = next - beat[^1];

            if (gap > fps / 2)
                return false;

            for (var j = beat[^1] + 1; j < next; j++)
            {
                if (changes[j] < MovedBy)
                    return false;
            }

            // Measured against the first gap, not the last: repeats drifting further apart a frame at
            // a time are an animation slowing down, not a beat.
            return beat.Count < 2 || Math.Abs(gap - (beat[1] - beat[0])) <= 1;
        }

        void Close()
        {
            if (run.Count < BeatRepeats)
                return;

            var every = (int)Math.Round((run[^1] - run[0]) / (double)(run.Count - 1));

            found.Add(new Stutter(run[0], run[^1], run.Count, every));
        }
    }

    /// <summary>
    /// Pictures held longer than <see cref="FreezeOverMs"/> — and no longer than
    /// <see cref="FreezeUpToMs"/> — while the film moves on both sides: in the <see cref="AroundMs"/>
    /// before and after, at least <see cref="MovingShare"/> of the frames moved, and the frames either
    /// side of the held picture clearly moved (<see cref="ClearlyMovedBy"/>) — motion cut short, not
    /// an animation turning round.
    /// </summary>
    /// <param name="changes">For each frame, how much it differs from the one before (<see cref="Change"/>).</param>
    /// <param name="fps">The film's frame rate.</param>
    /// <returns>Each freeze, with <see cref="Freeze.AtMs"/> as the number of the frame that was held.</returns>
    internal static List<Freeze> Freezes(IReadOnlyList<int> changes, int fps)
    {
        var moved = changes.Select(c => c >= MovedBy).ToList();

        var found = new List<Freeze>();
        var around = Math.Max(1, (int)Math.Round(AroundMs * fps / 1000.0));

        for (var i = 1; i < moved.Count;)
        {
            if (moved[i])
            {
                i++;
                continue;
            }

            var end = i;

            while (end < moved.Count && !moved[end])
                end++;

            // The picture before the run is up for the whole run and its own frame.
            var heldMs = (int)Math.Round((end - i + 1) * 1000.0 / fps);

            if (heldMs > FreezeOverMs && heldMs <= FreezeUpToMs
                && i - around >= 1 && end + around <= moved.Count
                && changes[i - 1] >= ClearlyMovedBy && changes[end] >= ClearlyMovedBy
                && Share(i - around, i) >= MovingShare && Share(end, end + around) >= MovingShare)
            {
                found.Add(new Freeze(i - 1, heldMs));
            }

            i = end;
        }

        return found;

        double Share(int from, int to)
        {
            var count = 0;

            for (var j = from; j < to; j++)
            {
                if (moved[j])
                    count++;
            }

            return count / (double)(to - from);
        }
    }

    private static int At(int frame, int fps) => (int)Math.Round(frame * 1000.0 / fps);
}

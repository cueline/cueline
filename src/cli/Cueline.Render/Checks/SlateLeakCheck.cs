namespace Cueline.Render;

/// <summary>
/// Looks at the finished film for the clapperboard, which must never be in it.
/// <para>
/// Everything that keeps the card out of the film is arithmetic on two readings of one moment, and
/// arithmetic can be wrong in ways nobody notices until a viewer sees a flash of magenta. So after
/// the film is cut, the head of every take in it is looked at — the only place the card can leak
/// in, because it is only ever up before a take's first step.
/// </para>
/// <para>
/// What is looked for is a <b>flash</b>, not a colour. A leaked card lasts one to three frames,
/// and it is often see-through — the encoder blends it into the application, or a frame catches it
/// half gone. An absolute colour test cannot tell that apart from an application that is simply
/// fuchsia; a change can. A frame counts as showing the card when most of it is much nearer to
/// magenta than the same picture a fifth of a second later. A fuchsia interface is still fuchsia a
/// fifth of a second later, so it never counts.
/// </para>
/// </summary>
internal sealed class SlateLeakCheck(string command = FfmpegCommands.Ffmpeg)
{
    /// <summary>The grid each frame is averaged down to. Thirty-two by eighteen keeps 16:9 whole.</summary>
    internal const int Columns = 32;

    /// <summary>See <see cref="Columns"/>.</summary>
    internal const int Rows = 18;

    /// <summary>How much of the head of each take is looked at.</summary>
    internal const int LookMs = 1000;

    /// <summary>
    /// How far before a take's first frame the look begins. The card is cut away on arithmetic, and
    /// the window should not share that arithmetic's mistakes.
    /// </summary>
    internal const int LookBeforeMs = 500;

    /// <summary>
    /// What each frame is compared with: the picture this much later. Longer than any leak (three
    /// frames are a tenth of a second), shorter than most of what an interface does on purpose.
    /// </summary>
    internal const int CompareAfterMs = 200;

    /// <summary>
    /// How much of a frame has to have flashed towards magenta before the frame counts as the card.
    /// The card fills the screen; a fading magenta toast does not.
    /// </summary>
    internal const double LeakingShare = 0.4;

    /// <summary>
    /// Returns the moments, in the finished film's milliseconds, of frames that show the card.
    /// Empty when the film is clean.
    /// </summary>
    /// <param name="filmPath">The finished film.</param>
    /// <param name="plan">The plan it was cut from, for where each take begins in it.</param>
    /// <param name="fps">The film's frame rate — steady, because the cutter makes it so.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <exception cref="RenderException">When the film could not be read where it should be.</exception>
    public async Task<IReadOnlyList<int>> FindAsync(
        string filmPath,
        FilmPlan plan,
        int fps,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);

        var leaks = new List<int>();
        var later = Math.Max(1, (int)Math.Round(CompareAfterMs * fps / 1000.0));
        var frames = new FilmFrames(command, filmPath, Columns, Rows, colour: true);

        foreach (var (fromMs, toMs) in Windows(plan))
        {
            using var pixels = new MemoryStream();

            await frames.ReadAsync(fromMs, toMs, fps, "to check it for the clapperboard", frame => pixels.Write(frame.Span), cancellationToken);

            leaks.AddRange(FlashFrames(pixels.GetBuffer().AsSpan(0, (int)pixels.Length), Columns * Rows, later)
                .Select(frame => fromMs + (int)Math.Round(frame * 1000.0 / fps)));
        }

        return leaks;
    }

    /// <summary>
    /// The stretches of the finished film to look at, one per take: from a little before the take's
    /// first frame to a second into it, and a little further for the frames each is compared with.
    /// <para>
    /// A second of the <b>take</b>, not of its first segment: a take cut in several places has its
    /// first second spread over several. And never before the end of the title card — a card in the
    /// brand's own colours fading into the application is a change, but not the clapperboard.
    /// </para>
    /// </summary>
    internal static List<(int FromMs, int ToMs)> Windows(FilmPlan plan)
    {
        var windows = new List<(int, int)>();

        // The end slate is film too, but after every take: it is not lead-in.
        var leadIn = plan.LeadInMs;
        var at = leadIn;
        int? previous = null;
        var headAt = 0;
        var headSeen = 0;

        // Nothing is looked at before this: the card, and after it any clip — neither is a take.
        var floor = leadIn;
        var headFloor = leadIn;

        foreach (var segment in plan.Segments)
        {
            // A clip spliced in is not part of any take's recording: the clapperboard cannot be in it,
            // and an animation in the brand's own colours is not the card.
            if (segment.Clip is not null)
            {
                at += segment.DurationMs;
                floor = at;
                continue;
            }

            if (segment.Take != previous)
            {
                if (previous is not null)
                    windows.Add(Window(headAt, headSeen, headFloor));

                headAt = at;
                headSeen = 0;
                headFloor = floor;
            }

            headSeen += segment.DurationMs;
            previous = segment.Take;
            at += segment.DurationMs;
        }

        if (previous is not null)
            windows.Add(Window(headAt, headSeen, headFloor));

        return [.. windows.Where(w => w.Item2 > w.Item1)];

        (int, int) Window(int head, int takeLength, int lowest)
            => (Math.Max(lowest, head - LookBeforeMs),
                Math.Min(plan.DurationMs, head + Math.Min(LookMs, takeLength) + CompareAfterMs));
    }

    /// <summary>
    /// The frames, by index, in which at least <see cref="LeakingShare"/> of the cells flashed
    /// towards magenta compared with the frame <paramref name="later"/> after them. The last
    /// <paramref name="later"/> frames have nothing to be compared with and are not judged.
    /// </summary>
    /// <param name="pixels">Frames of <paramref name="cells"/> cells each, three bytes a cell.</param>
    /// <param name="cells">How many cells a frame has.</param>
    /// <param name="later">How many frames ahead the comparison is.</param>
    internal static List<int> FlashFrames(ReadOnlySpan<byte> pixels, int cells, int later)
    {
        var flashes = new List<int>();
        var size = cells * 3;
        var count = pixels.Length / size;

        for (var frame = 0; frame + later < count; frame++)
        {
            var shifted = 0;

            for (var cell = 0; cell < cells; cell++)
            {
                var i = (frame * size) + (cell * 3);
                var j = ((frame + later) * size) + (cell * 3);

                if (Flashed(pixels[i], pixels[i + 1], pixels[i + 2], pixels[j], pixels[j + 1], pixels[j + 2]))
                    shifted++;
            }

            if (shifted >= cells * LeakingShare)
                flashes.Add(frame);
        }

        return flashes;
    }

    /// <summary>
    /// Whether one cell is the card's colour laid over what the same cell shows a moment later.
    /// <para>
    /// Laying magenta over anything raises red and blue and lowers green, whatever was underneath:
    /// half over white is <c>(247, 120, 250)</c> against <c>(238, 240, 244)</c>; half over a dark
    /// theme's <c>#110E1A</c> is <c>(136, 7, 140)</c> against <c>(17, 14, 26)</c>. Both move a long
    /// way towards magenta, and the cell itself is red and blue well above green. A cell that is
    /// fuchsia and stays fuchsia moves nowhere.
    /// </para>
    /// </summary>
    internal static bool Flashed(byte r, byte g, byte b, byte laterR, byte laterG, byte laterB)
    {
        var towards = ((r - laterR) + (b - laterB)) / 2.0 - (g - laterG);

        return towards >= 60
            && r - g >= 40
            && b - g >= 40
            && Math.Abs(r - b) <= 80;
    }
}

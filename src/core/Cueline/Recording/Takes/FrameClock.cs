namespace Cueline;

/// <summary>
/// Lays the frames a browser sends, whenever it sends them, on a steady clock of so many a second —
/// and counts how well the browser kept up.
/// <para>
/// The screencast hands over a frame each time the page is painted and the last one has been
/// acknowledged, not on a beat. A file wants a beat: each frame goes in at its own place on the
/// clock, which starts with the first one, and any place no frame arrived for is filled with the last
/// picture, so a still page is a still stretch of film and not a missing one. Two frames that land in
/// the same place keep the first; the second is dropped.
/// </para>
/// <para>
/// The clock runs at the film's own rate (<c>"encoding.fps"</c>). Recorded at any other, the cut has
/// to make up the difference by repeating or dropping frames — 25 a second cut to 30 repeats every
/// sixth, and everything that moves jerks five times a second.
/// </para>
/// </summary>
internal sealed class FrameClock
{
    private readonly int _fps;
    private double? _firstAt;
    private double? _lastAt;
    private bool _any;

    /// <summary>A clock of <paramref name="fps"/> frames a second.</summary>
    public FrameClock(int fps)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);

        _fps = fps;
    }

    /// <summary>How many frames have gone into the file so far.</summary>
    public long Written { get; private set; }

    /// <summary>How many frames the browser sent.</summary>
    public int Received { get; private set; }

    /// <summary>How many of them were not written, because an earlier one already had their place.</summary>
    public int Dropped { get; private set; }

    /// <summary>How many places were filled with the picture before, because no frame came for them.</summary>
    public long Repeated { get; private set; }

    /// <summary>The longest wait between two frames from the browser, in milliseconds.</summary>
    public int LongestGapMs { get; private set; }

    /// <summary>
    /// A frame stamped <paramref name="at"/> (seconds, on the browser's clock) has arrived: how many
    /// times to write the picture before it, and whether to write this one.
    /// </summary>
    public (long Repeat, bool Write) Arrive(double at)
    {
        Received++;

        _firstAt ??= at;

        if (_lastAt is { } previous)
            LongestGapMs = Math.Max(LongestGapMs, (int)Math.Round((at - previous) * 1000));

        _lastAt = at;

        var due = (long)Math.Floor((at - _firstAt.Value) * _fps);
        var repeat = _any ? Math.Max(0, due - Written) : 0;

        Written += repeat;
        Repeated += repeat;
        _any = true;

        if (Written <= due)
        {
            Written++;

            return (repeat, true);
        }

        Dropped++;

        return (repeat, false);
    }

    /// <summary>
    /// The recording ends at <paramref name="end"/> (seconds, on the browser's clock): how many times
    /// to write the last picture so the file lasts as long as the take did. Nothing when no frame came,
    /// and nothing when the end is not plainly on the same clock — a browser that counts from elsewhere
    /// never gets an hour of its last picture.
    /// </summary>
    public long HoldUntil(double end)
    {
        if (!_any || _firstAt is not { } first)
            return 0;

        var due = (long)Math.Floor((end - first) * _fps);

        if (due <= Written || due - Written >= _fps * 60L)
            return 0;

        var hold = due - Written;

        Written = due;

        return hold;
    }

    /// <summary>What the browser did for this take, for the timeline.</summary>
    public RecordedFrames Summary() => new(_fps, Received, Dropped, (int)Math.Min(Repeated, int.MaxValue), TimeSpan.FromMilliseconds(LongestGapMs));
}

namespace Cueline;

/// <summary>
/// How well the browser kept up with a take recorded from its screencast: what the cut prints, so a
/// stall is seen in the log of the run that had it, not guessed at from a film that jerks.
/// </summary>
/// <param name="Fps">The rate the take was written at.</param>
/// <param name="Received">How many frames the browser sent.</param>
/// <param name="Dropped">How many of them were not written, because an earlier one already had their place on the clock.</param>
/// <param name="Repeated">How many places on the clock were filled with the picture before, because no frame came for them.</param>
/// <param name="LongestGap">The longest wait between two frames from the browser — a stall, when it is well over one frame.</param>
public sealed record RecordedFrames(int Fps, int Received, int Dropped, int Repeated, TimeSpan LongestGap)
{
    /// <summary><see cref="LongestGap"/> in whole milliseconds.</summary>
    internal int LongestGapMs => (int)LongestGap.TotalMilliseconds;
}

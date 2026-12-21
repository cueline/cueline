namespace Cueline;

/// <summary>
/// A span to remove from the finished film, and to pull everything after it back by.
/// <para>
/// This is off-camera work: waiting for a background job, resetting a fixture, letting a directory
/// replicate. The camera runs throughout, so the only way it leaves the film is by being named
/// here. Without it, a minute of waiting sits in the middle of a tutorial as a motionless screen.
/// </para>
/// </summary>
/// <param name="From">Where the span starts, on the run's clock.</param>
/// <param name="To">Where it ends.</param>
public sealed record TimelineCut(TimeSpan From, TimeSpan To)
{
    /// <summary><see cref="From"/> in whole milliseconds.</summary>
    internal int FromMs => (int)From.TotalMilliseconds;

    /// <summary><see cref="To"/> in whole milliseconds.</summary>
    internal int ToMs => (int)To.TotalMilliseconds;
}

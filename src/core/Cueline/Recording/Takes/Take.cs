namespace Cueline;

/// <summary>
/// One stretch of a run recorded into its own video file.
/// <para>
/// A story opens a new take when it has to change identity mid-film — signing in as somebody else
/// without a sign-out menu appearing on camera. A fresh browser context has no cookies and no
/// session storage, so the previous sign-in is simply gone, and nothing had to be clicked to make
/// it happen. What the viewer sees is a cut.
/// </para>
/// <para>
/// Each take is its own video file with its own clock starting at zero, so the times here are on
/// the run's clock and the renderer rebases them onto each file. What ties the two together is
/// <see cref="SlateEndedAt"/> — see <c>SlateCard</c>.
/// </para>
/// </summary>
/// <param name="Index">Which take this is, from zero.</param>
/// <param name="VideoPath">Where its video ended up, or <c>null</c> when nothing was recorded.</param>
/// <param name="StartedAt">When its browser context was created, on the run's clock.</param>
/// <param name="ClosedAt">When its recording stopped, on the run's clock.</param>
/// <param name="SlateEndedAt">
/// When the clapperboard came down, on the run's clock, or <c>null</c> when this take had none.
/// <para>
/// The renderer finds the same instant in the picture — the last frame still showing the card — and
/// the difference between the two is how far this take's clock runs ahead of its own file. It is
/// the only honest way to get that number: the recorder starts seconds after it is asked to, and
/// the file's declared duration overstates itself by a second of motionless tail.
/// </para>
/// </param>
/// <param name="Intrusions">
/// The windows that came up over a desktop recording of this take and were let be — see
/// <see cref="FrameGuardMode.Warn"/> — or <c>null</c> when there were none.
/// </param>
/// <param name="Frames">
/// How well the browser kept up while this take was recorded from its screencast, or <c>null</c> when
/// it was recorded some other way.
/// </param>
public sealed record Take(
    int Index,
    string? VideoPath,
    TimeSpan StartedAt,
    TimeSpan ClosedAt,
    TimeSpan? SlateEndedAt = null,
    IReadOnlyList<Intrusion>? Intrusions = null,
    RecordedFrames? Frames = null)
{
    /// <summary><see cref="StartedAt"/> in whole milliseconds.</summary>
    internal int StartedAtMs => (int)StartedAt.TotalMilliseconds;

    /// <summary><see cref="ClosedAt"/> in whole milliseconds.</summary>
    internal int ClosedAtMs => (int)ClosedAt.TotalMilliseconds;

    /// <summary><see cref="SlateEndedAt"/> in whole milliseconds.</summary>
    internal int? SlateEndedAtMs => SlateEndedAt is { } value ? (int)value.TotalMilliseconds : null;

    /// <summary>A take whose times are whole milliseconds on the run's clock, as the engines measure them.</summary>
    internal static Take Measured(
        int index,
        string? videoPath,
        int startedAtMs,
        int closedAtMs,
        int? slateEndedAtMs,
        IReadOnlyList<Intrusion>? intrusions = null,
        RecordedFrames? frames = null)
        => new(
            index,
            videoPath,
            TimeSpan.FromMilliseconds(startedAtMs),
            TimeSpan.FromMilliseconds(closedAtMs),
            slateEndedAtMs is { } slate ? TimeSpan.FromMilliseconds(slate) : null,
            intrusions,
            frames);
}

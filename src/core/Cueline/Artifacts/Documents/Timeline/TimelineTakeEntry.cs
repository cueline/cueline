namespace Cueline.Artifacts;

/// <summary>
/// One take: its file, and everything that happened in it, measured from the take's own start.
/// <para>
/// A take's clock and its video file do not start together, and the gap is not small: the recorder
/// begins seconds after it is asked to. <see cref="SlateEndedAtMs"/> is what closes it — the moment
/// the clapperboard came down, which the renderer also finds in the picture. The difference between
/// the two readings is exactly how far this take's clock runs ahead of its file.
/// </para>
/// <para>
/// <see cref="ClosedAtMs"/> minus the file's declared length cannot serve that purpose: that
/// length overstates itself by about a second of motionless tail.
/// </para>
/// <para>
/// <see cref="Intrusions"/> are the windows that came up over a desktop recording and were let be,
/// because the project's frame guard only warns. Absent when there were none — which is every
/// browser take.
/// </para>
/// <para>
/// <see cref="Frames"/> is how well the browser kept up while a take was recorded from its
/// screencast: what the cut prints beside the film. Absent for a take recorded any other way.
/// </para>
/// </summary>
internal sealed record TimelineTakeEntry(
    int N,
    string? Video,
    int ClosedAtMs,
    IReadOnlyList<TimelineStepEntry> Steps,
    IReadOnlyList<TimelineCutEntry> Cuts,
    int? SlateEndedAtMs = null,
    IReadOnlyList<TimelineIntrusionEntry>? Intrusions = null,
    TimelineFramesEntry? Frames = null);

namespace Cueline.Artifacts;

/// <summary>
/// Where each step landed in the recording, take by take.
/// <para>
/// A run is usually one take and one video file. It is more than one when the story had to change
/// identity partway: a fresh browser context has no sign-in, so the previous one is gone without
/// anything being clicked on camera. Each take is its own file with its own clock starting at zero,
/// and the renderer joins them in order.
/// </para>
/// </summary>
internal sealed record TimelineDocument(
    string Cueline,
    IReadOnlyList<TimelineTakeEntry> Takes);

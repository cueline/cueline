namespace Cueline.Artifacts;

/// <summary>
/// How a Windows desktop application is recorded: <c>"desktop": { "frameGuard": ... }</c>.
/// </summary>
internal sealed record DesktopEntry
{
    /// <summary>
    /// What happens when a window that is not the application's comes up over the recorded picture —
    /// a notification, a message from Teams, a program that brings itself to the front:
    /// <c>"fail"</c> (the default) stops the recording, deletes it and fails the run naming the
    /// window; <c>"warn"</c> carries on and the render names every window and when it appeared;
    /// <c>"off"</c> does not look.
    /// </summary>
    public string FrameGuard { get; init; } = "fail";

    /// <summary>
    /// Whether a desktop story recorded on this desktop refuses to start when the primary display is
    /// scaled to anything but 100 %. Off (the default), the render only warns, before anything is
    /// said or recorded, and <c>cueline doctor</c> names it as a problem. One for the whole project:
    /// it is about the machine, not one film.
    /// </summary>
    public bool RequireScale100 { get; init; }
}

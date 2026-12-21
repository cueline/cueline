namespace Cueline;

/// <summary>
/// What happens when a window that is not the application's comes up over a desktop recording:
/// <c>"desktop": { "frameGuard": ... }</c> in <c>cueline.json</c>.
/// <para>
/// A desktop recording films a rectangle of the screen, not the application, so whatever lies on
/// top of that rectangle is in the film: a message from Teams, a reminder from Outlook, a program
/// that brings itself to the front. The backdrop behind the application covers what lies under it;
/// this covers what comes over it.
/// </para>
/// </summary>
public enum FrameGuardMode
{
    /// <summary>
    /// The recording stops at once and is deleted, and the run fails naming the window. Nothing of
    /// it can reach a film. The default.
    /// </summary>
    Fail,

    /// <summary>
    /// The recording carries on; every window is written down with when it appeared, and the
    /// render names them.
    /// </summary>
    Warn,

    /// <summary>Nobody watches.</summary>
    Off,
}

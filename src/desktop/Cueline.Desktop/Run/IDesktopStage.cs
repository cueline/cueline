using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// Where a story is played out on the desktop: the application's window, on top of everything a
/// <see cref="IScene"/> already is — the tempo, the cursor, the marks.
/// <para>
/// Desktop objects are given this, not a window, for the same reason page objects are given a stage
/// rather than a page: a new take restarts the application, and anything holding the old window
/// would be holding a window that no longer exists.
/// </para>
/// </summary>
public interface IDesktopStage : IScene
{
    /// <summary>The application's top-level window, as it is right now.</summary>
    AutomationElement Window { get; }

    /// <summary>
    /// Where the recorded picture's top-left corner is on the screen, in physical pixels. Every
    /// position Cueline writes down is relative to it.
    /// </summary>
    (int X, int Y) Origin { get; }
}

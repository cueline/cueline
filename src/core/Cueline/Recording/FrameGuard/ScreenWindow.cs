namespace Cueline;

/// <summary>
/// One top-level window, as the frame guard needs to know it. Read from Windows by
/// <c>Cueline.Desktop</c>; made up by hand in a test.
/// </summary>
/// <param name="Handle">The window's handle, which tells one window from another while it lives.</param>
/// <param name="ProcessId">The process it belongs to.</param>
/// <param name="Process">That process's file name — <c>ms-teams.exe</c>.</param>
/// <param name="ClassName">Its window class.</param>
/// <param name="Title">Its title, or empty.</param>
/// <param name="Bounds">Where it is on the screen, as drawn, in physical pixels.</param>
internal sealed record ScreenWindow(long Handle, int ProcessId, string Process, string ClassName, string Title, PixelRect Bounds)
{
    /// <summary>The program's own name for itself — the file's description — for a window with no title.</summary>
    public string? Program { get; init; }

    /// <summary>Whether Windows shows it at all.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>
    /// Whether the compositor hides it although it is "visible": how Windows keeps the start menu, the
    /// search box and a closed notification around without showing them.
    /// </summary>
    public bool Cloaked { get; init; }

    /// <summary>Whether it is minimised.</summary>
    public bool Minimized { get; init; }

    /// <summary>
    /// Whether it is a layered window the mouse passes through — an overlay. Most draw nothing
    /// (a graphics driver's, a game bar's), and a guard that stopped for every one of them would stop
    /// every recording on the machines that have them.
    /// </summary>
    public bool ClickThroughOverlay { get; init; }

    /// <summary>How opaque it is, when it says, from 0 (invisible) to 255.</summary>
    public byte? Alpha { get; init; }

    /// <summary>The process of the window that owns this one — a dialog's application — or <c>null</c>.</summary>
    public int? OwnerProcessId { get; init; }

    /// <summary>
    /// The processes that started this window's process, nearest first: a helper process of the
    /// application under test is the application too.
    /// </summary>
    public IReadOnlyList<int> Ancestors { get; init; } = [];
}

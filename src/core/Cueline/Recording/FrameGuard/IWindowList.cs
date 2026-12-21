namespace Cueline;

/// <summary>Where the frame guard learns what is on the screen.</summary>
internal interface IWindowList
{
    /// <summary>
    /// Every top-level window above the application's, topmost first — the ones that would be in
    /// the picture if they overlapped it.
    /// </summary>
    IReadOnlyList<ScreenWindow> AboveTheApplication();
}

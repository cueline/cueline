namespace Cueline.Desktop;

/// <summary>What application to open, where to put its window, and how to film it.</summary>
public sealed record DesktopOptions : StoryOptions
{
    /// <summary>
    /// Options with the clapperboard held for three seconds rather than a browser's four: ffmpeg's
    /// start-up on a loaded machine, with room to spare.
    /// </summary>
    public DesktopOptions() => SlateHold = TimeSpan.FromSeconds(3);

    /// <summary>
    /// What to start: an executable, a path, or anything the shell can open — <c>notepad.exe</c>,
    /// <c>C:\Tools\MyApp.exe</c>.
    /// </summary>
    /// <remarks>
    /// Started through the Windows shell, as if typed into Run: a name on the PATH, a path, a document
    /// or a URL is opened with whatever the system associates with it, and <see cref="Arguments"/> is
    /// passed as one command line. Set it only from the story's own code or configuration, never from
    /// input the story does not control.
    /// </remarks>
    public string? Launch { get; init; }

    /// <summary>Arguments handed to <see cref="Launch"/>.</summary>
    public string? Arguments { get; init; }

    /// <summary>
    /// The process that owns the controls, by name without <c>.exe</c>, when it is not the one that
    /// was started.
    /// <para>
    /// Often it is not. A launcher such as <c>MyApp.exe</c> may hand over to <c>MyApp.Host</c> and
    /// exit, and the window around it may belong to yet another process, such as
    /// <c>ApplicationFrameHost</c>. The window used is the top-level one containing controls of this
    /// process. Left empty, the name of <see cref="Launch"/> is used.
    /// </para>
    /// </summary>
    public string? ProcessName { get; init; }

    /// <summary>
    /// The folder the application is started in. Left empty, a <see cref="Launch"/> given as a full
    /// path starts in its own folder, and anything else in the current one.
    /// <para>
    /// Many programs find their own files — styles, plug-ins, settings — relative to the folder they
    /// were started in, and fail at once when that is the test runner's.
    /// </para>
    /// </summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// The automation id of the window to film, when the application opens more than one — a splash
    /// screen first, or a panel in a window of its own beside the main one. Left empty, the first
    /// window of the process is filmed.
    /// </summary>
    public string? Window { get; init; }

    /// <summary>Where the window's top-left corner is put on the screen, in physical pixels.</summary>
    public int Left { get; init; } = 40;

    /// <summary>Where the window's top edge is put on the screen, in physical pixels.</summary>
    public int Top { get; init; } = 40;

    /// <summary>
    /// What happens when a window that is not the application's comes up over the recording. Taken
    /// from <c>"desktop": { "frameGuard": ... }</c> in <c>cueline.json</c> when left unset; stopping
    /// the run when it is unset there too. See <see cref="FrameGuardMode"/>.
    /// </summary>
    public FrameGuardMode? FrameGuard { get; init; }

    /// <summary>
    /// Programs whose windows belong to the application although it did not start them, by name
    /// without <c>.exe</c> — a helper that draws the application's progress dialogs from a process of
    /// its own, started by a broker rather than by the application (Visual Studio's
    /// <c>ServiceHub.ThreadedWaitDialog</c>). The frame guard never counts their windows as
    /// intruders. Empty by default: nothing is trusted for its name unless the story says so.
    /// </summary>
    public IReadOnlyList<string> Companions { get; init; } = [];

    /// <summary>How long to wait for the application's window to appear.</summary>
    public TimeSpan WindowTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Whether to close the application when the run ends. On by default: the next take, and the
    /// next story, should start from a fresh application rather than from whatever this one left.
    /// </summary>
    public bool CloseOnExit { get; init; } = true;
}

namespace Cueline;

/// <summary>
/// Watches the recorded rectangle for windows that do not belong there.
/// <para>
/// Each <see cref="Check"/> looks at the windows above the application, keeps the ones that overlap
/// the picture and are nobody's business being there, and reports each one once — when it appears.
/// A window that goes away and comes back (a notification, the next message) is reported again.
/// </para>
/// <para>
/// What belongs there: every window of the process the story runs in — Cueline's own (the
/// clapperboard, the click ring, the light) and any the story lays over the picture itself, such as
/// a board drawn in a window of its own — and every window of the application under test: its
/// menus, tooltips and dialogs are what the film is about, whichever of its processes draws them. Windows nobody can see — hidden, cloaked, minimised,
/// fully transparent, or a click-through overlay — are no window as far as a film is concerned.
/// </para>
/// <para>
/// Off camera, nothing is reported: that stretch is cut out of the film. A window still there when
/// the camera comes back is reported then, because it is about to be filmed.
/// </para>
/// </summary>
internal sealed class FrameGuard
{
    private readonly IWindowList _windows;
    private readonly PixelRect _picture;
    private readonly IReadOnlySet<int> _application;
    private readonly IReadOnlyCollection<string> _companions;
    private readonly int _self;
    private readonly Func<int> _nowMs;
    private readonly Func<bool> _offCamera;
    private readonly int _take;
    private readonly object _gate = new();
    private readonly List<Intrusion> _intrusions = [];
    private HashSet<long> _present = [];

    /// <param name="windows">What is on the screen.</param>
    /// <param name="picture">The recorded rectangle of the screen, in physical pixels.</param>
    /// <param name="mode">What to do about a window. <see cref="FrameGuardMode.Off"/> checks nothing.</param>
    /// <param name="application">The processes of the application under test.</param>
    /// <param name="self">This process — the one Cueline's and the story's own windows belong to.</param>
    /// <param name="nowMs">Milliseconds since the take began.</param>
    /// <param name="offCamera">Whether what is played now will be cut out of the film.</param>
    /// <param name="take">Which take this is, from zero.</param>
    /// <param name="companions">
    /// Programs, by name without <c>.exe</c>, whose windows belong to the application although it
    /// did not start them.
    /// </param>
    public FrameGuard(
        IWindowList windows,
        PixelRect picture,
        FrameGuardMode mode,
        IReadOnlySet<int> application,
        int self,
        Func<int> nowMs,
        Func<bool>? offCamera = null,
        int take = 0,
        IReadOnlyCollection<string>? companions = null)
    {
        _windows = windows ?? throw new ArgumentNullException(nameof(windows));
        _picture = picture;
        Mode = mode;
        _application = application ?? throw new ArgumentNullException(nameof(application));
        _self = self;
        _nowMs = nowMs ?? throw new ArgumentNullException(nameof(nowMs));
        _offCamera = offCamera ?? (() => false);
        _take = take;
        _companions = companions ?? [];
    }

    /// <summary>What to do about a window.</summary>
    public FrameGuardMode Mode { get; }

    /// <summary>Raised, once, for the first window seen in <see cref="FrameGuardMode.Fail"/> mode.</summary>
    public event Action<Intrusion>? Faulted;

    /// <summary>The first window seen in <see cref="FrameGuardMode.Fail"/> mode, or <c>null</c>.</summary>
    public Intrusion? Fault { get; private set; }

    /// <summary>Every window reported so far, in the order they appeared.</summary>
    public IReadOnlyList<Intrusion> Intrusions
    {
        get
        {
            lock (_gate)
                return [.. _intrusions];
        }
    }

    /// <summary>
    /// Looks once, and returns the windows that appeared since the last look. Safe to call from any
    /// thread; calls do not overlap.
    /// </summary>
    public IReadOnlyList<Intrusion> Check()
    {
        if (Mode == FrameGuardMode.Off)
            return [];

        Intrusion? faulted = null;
        IReadOnlyList<Intrusion> found;

        lock (_gate)
            found = Look(ref faulted);

        // Told outside the lock: whoever listens stops a recorder, and nothing that slow should hold
        // up a thread asking for the list.
        if (faulted is not null)
            Faulted?.Invoke(faulted);

        return found;
    }

    private List<Intrusion> Look(ref Intrusion? faulted)
    {
        if (Fault is not null)
            return [];

        var over = _windows.AboveTheApplication().Where(Intrudes).ToList();
        var now = over.Select(w => w.Handle).ToHashSet();

        // Off camera nothing is new: the window is not remembered either, so one still there when
        // the camera comes back is reported then.
        if (_offCamera())
        {
            _present.IntersectWith(now);
            return [];
        }

        var found = new List<Intrusion>();

        foreach (var window in over.Where(w => !_present.Contains(w.Handle)))
            found.Add(new Intrusion(TimeSpan.FromMilliseconds(_nowMs()), NameOf(window), window.Process, IsNotification(window), _take));

        _present = now;
        _intrusions.AddRange(found);

        if (Mode == FrameGuardMode.Fail && found.Count > 0)
        {
            Fault = found[0];
            faulted = Fault;
        }

        return found;
    }

    /// <summary>Whether this window is over the picture and has no business being there.</summary>
    public bool Intrudes(ScreenWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (!window.Visible || window.Cloaked || window.Minimized || window.ClickThroughOverlay || window.Alpha == 0)
            return false;

        if (!window.Bounds.Overlaps(_picture))
            return false;

        if (window.ProcessId == _self || _application.Contains(window.ProcessId)
            || (window.OwnerProcessId is { } owner && _application.Contains(owner))
            || window.Ancestors.Any(_application.Contains)
            || window.Ancestors.Contains(_self))
            return false;

        if (_companions.Count > 0)
        {
            // Not Path.GetFileNameWithoutExtension: "ServiceHub.ThreadedWaitDialog" would lose half its name.
            var program = WithoutExe(window.Process);

            if (_companions.Any(c => string.Equals(WithoutExe(c), program, StringComparison.OrdinalIgnoreCase)))
                return false;
        }

        return true;
    }

    private static string WithoutExe(string program)
        => program.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? program[..^4] : program;

    /// <summary>
    /// Whether this is one of Windows' own notifications: a toast is a window of the shell's
    /// experience host, not of the program that sent it.
    /// </summary>
    public static bool IsNotification(ScreenWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        return window.ClassName == "Windows.UI.Core.CoreWindow"
            && window.Process.Equals("ShellExperienceHost.exe", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>What <see cref="NameOf"/> calls the Windows taskbar.</summary>
    public const string Taskbar = "Taskbar";

    /// <summary>
    /// Whether this is the Windows taskbar. It is always on top, so a picture that reaches down to
    /// it has the taskbar in it from the first frame — a fault of where the picture is, not of
    /// anything that came up, and named so that the message can say so.
    /// </summary>
    public static bool IsTaskbar(ScreenWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        return window.ClassName is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"
            && window.Process.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The name a person knows the window by: its title, else its program's, else its class.</summary>
    public static string NameOf(ScreenWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (IsTaskbar(window))
            return Taskbar;

        if (!string.IsNullOrWhiteSpace(window.Title))
            return window.Title.Trim();

        if (!string.IsNullOrWhiteSpace(window.Program))
            return window.Program.Trim();

        return window.ClassName;
    }
}

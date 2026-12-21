using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Cueline.Desktop;

/// <summary>
/// The top-level windows Windows has above the application's, read with <c>EnumWindows</c> — which
/// lists them in z-order, topmost first, so everything listed before the application's window is
/// on top of it.
/// <para>
/// The list stops at the first of <see cref="_stops"/>: the application's window, or the backdrop
/// Cueline puts directly behind it. The backdrop is the safety net for an application that swapped
/// its window — a start window giving way to a main one — so that the guard never reaches the
/// windows underneath, which the backdrop hides from the film anyway.
/// </para>
/// </summary>
internal sealed class WindowList(params IntPtr[] stops) : IWindowList
{
    // How long a process's name and ancestry are trusted. Processes do not change their parents,
    // and checking ten times a second must not mean ten process snapshots a second.
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(2);

    private readonly HashSet<IntPtr> _stops = [.. stops.Where(s => s != IntPtr.Zero)];
    private readonly Dictionary<int, (string Name, string? Program)> _names = [];
    private Dictionary<int, int> _parents = [];
    private DateTime _parentsAt = DateTime.MinValue;

    public IReadOnlyList<ScreenWindow> AboveTheApplication()
    {
        var handles = new List<IntPtr>();

        Native.EnumWindows(
            (window, _) =>
            {
                if (_stops.Contains(window))
                    return false;

                handles.Add(window);
                return true;
            },
            IntPtr.Zero);

        var found = new List<ScreenWindow>(handles.Count);

        foreach (var handle in handles)
        {
            // Read cheaply first: most windows above the application are hidden, and nothing more
            // needs asking of those.
            if (!Native.IsWindowVisible(handle))
                continue;

            if (Read(handle) is { } window)
                found.Add(window);
        }

        return found;
    }

    private ScreenWindow? Read(IntPtr handle)
    {
        // No thread is a window gone since it was listed.
        if (Native.GetWindowThreadProcessId(handle, out var pid) == 0 || pid == 0)
            return null;

        var id = (int)pid;
        var (process, program) = NameOf(id);
        var exStyle = (long)Native.GetWindowLongPtr(handle, Native.GwlExStyle);
        var layered = (exStyle & Native.WsExLayered) != 0;
        var owner = Native.GetWindow(handle, Native.GwOwner);
        int? ownerProcess = null;

        if (owner != IntPtr.Zero && Native.GetWindowThreadProcessId(owner, out var ownerPid) != 0)
            ownerProcess = (int)ownerPid;

        return new ScreenWindow(handle.ToInt64(), id, process, ClassOf(handle), TitleOf(handle), BoundsOf(handle))
        {
            Program = program,
            Visible = true,
            Cloaked = Native.DwmGetWindowAttribute(handle, Native.DwmCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0,
            Minimized = Native.IsIconic(handle),
            ClickThroughOverlay = layered && (exStyle & Native.WsExTransparent) != 0,
            Alpha = layered
                && Native.GetLayeredWindowAttributes(handle, out _, out var alpha, out var flags)
                && (flags & Native.LayeredAlpha) != 0
                    ? alpha
                    : null,
            OwnerProcessId = ownerProcess,
            Ancestors = AncestorsOf(id),
        };
    }

    /// <summary>
    /// Where the window is drawn. The compositor's frame, not <c>GetWindowRect</c>: on Windows 10 and
    /// 11 the latter includes an invisible resizing border several pixels wide, and a window beside
    /// the picture would be taken for one over it.
    /// </summary>
    private static PixelRect BoundsOf(IntPtr handle)
    {
        if (Native.DwmGetWindowAttribute(handle, Native.DwmExtendedFrameBounds, out Native.Rect frame, Marshal.SizeOf<Native.Rect>()) != 0
            && !Native.GetWindowRect(handle, out frame))
            return default;

        return new PixelRect(frame.Left, frame.Top, frame.Right - frame.Left, frame.Bottom - frame.Top);
    }

    private static string ClassOf(IntPtr handle)
    {
        var buffer = new char[256];
        var length = Native.GetClassName(handle, buffer, buffer.Length);

        return length > 0 ? new string(buffer, 0, length) : string.Empty;
    }

    private static string TitleOf(IntPtr handle)
    {
        var buffer = new char[512];
        var length = Native.InternalGetWindowText(handle, buffer, buffer.Length);

        return length > 0 ? new string(buffer, 0, length) : string.Empty;
    }

    /// <summary>A process's file name and the description its file gives, remembered per process.</summary>
    private (string Name, string? Program) NameOf(int pid)
    {
        if (_names.TryGetValue(pid, out var known))
            return known;

        var name = $"process {pid}";
        string? program = null;

        try
        {
            using var process = Process.GetProcessById(pid);

            name = $"{process.ProcessName}.exe";

            // The description is what a person knows the program by — "Microsoft Teams", not
            // "ms-teams". Reading it needs the right to open the process, which a program running
            // as administrator does not give; the file name is enough then.
            program = process.MainModule?.FileVersionInfo.FileDescription;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            // Gone already, or not ours to open: the name, or the number, is what there is.
        }

        return _names[pid] = (name, string.IsNullOrWhiteSpace(program) ? null : program);
    }

    /// <summary>The processes that started this one, nearest first.</summary>
    private List<int> AncestorsOf(int pid)
    {
        // A process younger than the snapshot is not in it, and without its parents a window the
        // story itself just opened would look like nobody's: such a process is looked up at once.
        if (DateTime.UtcNow - _parentsAt > Fresh || !_parents.ContainsKey(pid))
        {
            _parents = Parents();
            _parentsAt = DateTime.UtcNow;
        }

        var found = new List<int>();
        var seen = new HashSet<int> { pid };

        // A parent's number can be reused by an unrelated process after the parent exits, so a
        // chain can loop; the set stops it.
        while (_parents.TryGetValue(pid, out var parent) && parent != 0 && seen.Add(parent))
        {
            found.Add(parent);
            pid = parent;
        }

        return found;
    }

    private static Dictionary<int, int> Parents()
    {
        var map = new Dictionary<int, int>();
        var snapshot = Native.CreateToolhelp32Snapshot(Native.SnapshotProcesses, 0);

        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1))
            return map;

        try
        {
            var entry = new Native.ProcessEntry { Size = (uint)Marshal.SizeOf<Native.ProcessEntry>() };

            for (var more = Native.Process32First(snapshot, ref entry); more; more = Native.Process32Next(snapshot, ref entry))
                map[(int)entry.ProcessId] = (int)entry.ParentProcessId;
        }
        finally
        {
            Native.CloseHandle(snapshot);
        }

        return map;
    }
}

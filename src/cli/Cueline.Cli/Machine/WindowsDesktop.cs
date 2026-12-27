using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Microsoft.Win32;

// Every DLL this assembly imports is a Windows one in System32: load it from there only, never from
// the application's folder or the current one, where a planted copy would be found first.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Cueline.Cli;

/// <summary>Reads <see cref="DesktopReadiness"/> from this Windows machine.</summary>
[SupportedOSPlatform("windows")]
internal static class WindowsDesktop
{
    /// <summary>Programs that record the screen, by process name, and what people call them.</summary>
    internal static readonly (string Process, string Name)[] KnownRecorders =
    [
        ("obs64", "OBS Studio"), ("obs32", "OBS Studio"), ("obs", "OBS Studio"),
        ("ShareX", "ShareX"),
        ("bdcam", "Bandicam"),
        ("CamtasiaStudio", "Camtasia"), ("CamRecorder", "Camtasia Recorder"), ("Camtasia", "Camtasia"),
        ("SnagitCapture", "Snagit"), ("Snagit32", "Snagit"),
        ("ScreenToGif", "ScreenToGif"),
        ("Loom", "Loom"),
        ("GameBar", "Xbox Game Bar"),
    ];

    /// <summary>Programs whose notifications are the usual intruders, by process name.</summary>
    internal static readonly (string Process, string Name)[] KnownNotifiers =
    [
        ("ms-teams", "Microsoft Teams"), ("Teams", "Microsoft Teams (classic)"),
        ("OUTLOOK", "Outlook"), ("olk", "Outlook"),
        ("slack", "Slack"),
        ("Discord", "Discord"),
        ("Telegram", "Telegram"),
        ("WhatsApp", "WhatsApp"),
        ("Signal", "Signal"),
        ("thunderbird", "Thunderbird"),
    ];

    /// <summary>Looks.</summary>
    public static DesktopReadiness Read()
    {
        var doNotDisturb = ReadDoNotDisturb(out var doNotDisturbBlocked);
        var notificationsRead = SystemRead.TryRead(ReadNotificationsOff, out var notificationsOff);
        var gameBarRead = SystemRead.TryRead(ReadGameBarRecording, out var gameBar);
        var programsBlocked = false;
        var recorders = Running(KnownRecorders, ref programsBlocked);
        var notifiers = Running(KnownNotifiers, ref programsBlocked);

        return new DesktopReadiness(doNotDisturb, notificationsOff, recorders, notifiers, gameBar, ReadDisplays())
        {
            DoNotDisturbBlocked = doNotDisturbBlocked,
            NotificationsBlocked = !notificationsRead,
            ProgramsBlocked = programsBlocked,
            GameBarBlocked = !gameBarRead,
        };
    }

    /// <summary>
    /// Whether Do Not Disturb is on, or <c>null</c> when Windows would not say.
    /// <para>
    /// Windows has no documented way to ask. <c>SHQueryUserNotificationState</c> is documented, and
    /// answers "accepts notifications" with Do Not Disturb on — checked on Windows 11 build 26200 —
    /// so it is not used. What the shell itself reads is the notification facility state
    /// <c>WNF_SHEL_QUIETHOURS_ACTIVE_PROFILE_CHANGED</c>: 0 when off, 1 (priority only — what Do Not
    /// Disturb sets on Windows 11) or 2 (alarms only) when on. It is undocumented, so anything
    /// unexpected — the call failing, an unknown value — is reported as unknown rather than guessed.
    /// </para>
    /// </summary>
    public static bool? ReadDoNotDisturb(out bool blocked)
    {
        blocked = false;

        try
        {
            var name = QuietHoursState;
            var buffer = new byte[16];
            var size = (uint)buffer.Length;

            var status = NtQueryWnfStateData(ref name, IntPtr.Zero, IntPtr.Zero, out _, buffer, ref size);

            blocked = status == AccessDenied;

            if (status != 0 || size < 4)
                return null;

            return BitConverter.ToInt32(buffer, 0) switch
            {
                0 => false,
                1 or 2 => true,
                _ => null,
            };
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <summary>STATUS_ACCESS_DENIED.</summary>
    private const int AccessDenied = unchecked((int)0xC0000022);

    /// <summary>WNF_SHEL_QUIETHOURS_ACTIVE_PROFILE_CHANGED.</summary>
    private const ulong QuietHoursState = 0x0D83063EA3BF1C75;

    /// <summary>
    /// The master switch for notifications: <c>NOC_GLOBAL_SETTING_TOASTS_ENABLED</c> is written as 0
    /// when they are switched off, and is absent until somebody first touches the switch.
    /// </summary>
    private static bool? ReadNotificationsOff()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings");

        return key?.GetValue("NOC_GLOBAL_SETTING_TOASTS_ENABLED") is int enabled ? enabled == 0 : null;
    }

    /// <summary>Whether Game Bar keeps recording the last minutes in the background.</summary>
    private static bool? ReadGameBarRecording()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\GameDVR");

        return key?.GetValue("HistoricalCaptureEnabled") is int historical ? historical != 0 : null;
    }

    private static List<string> Running((string Process, string Name)[] known, ref bool blocked)
    {
        var found = new List<string>();

        foreach (var (process, name) in known)
        {
            Process[] running;

            try
            {
                running = Process.GetProcessesByName(process);
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                blocked = true;

                break;
            }

            if (running.Length > 0 && !found.Contains($"{name} ({process}.exe)"))
                found.Add($"{name} ({process}.exe)");

            foreach (var each in running)
                each.Dispose();
        }

        return found;
    }

    /// <summary>
    /// Every display in physical pixels. Asked as a per-monitor-aware thread, which is how a desktop
    /// recording sees the screen; otherwise Windows answers in scaled pixels and a 2560-pixel display
    /// at 150 % looks like a 1707-pixel one.
    /// </summary>
    private static List<DisplayInfo> ReadDisplays()
    {
        try
        {
            return ReadDisplaysAware();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // A Windows too old to have per-monitor awareness: no displays to report rather than a crash.
            return [];
        }
    }

    private static List<DisplayInfo> ReadDisplaysAware()
    {
        var displays = new List<DisplayInfo>();
        var previous = SetThreadDpiAwarenessContext(new IntPtr(-4));

        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
            {
                var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };

                if (!GetMonitorInfo(monitor, ref info))
                    return true;

                int? scale = null;

                try
                {
                    if (GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 && dpi > 0)
                        scale = (int)Math.Round(dpi * 100 / 96.0);
                }
                catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
                {
                    // Windows 7: no per-monitor scaling to ask about.
                }

                displays.Add(new DisplayInfo(
                    info.Monitor.Left,
                    info.Monitor.Top,
                    info.Monitor.Right - info.Monitor.Left,
                    info.Monitor.Bottom - info.Monitor.Top,
                    scale,
                    (info.Flags & 1) != 0,
                    info.Work.Right - info.Work.Left,
                    info.Work.Bottom - info.Work.Top));

                return true;
            }, IntPtr.Zero);
        }
        finally
        {
            if (previous != IntPtr.Zero)
                SetThreadDpiAwarenessContext(previous);
        }

        return displays;
    }

    private delegate bool MonitorProcedure(IntPtr monitor, IntPtr context, IntPtr rect, IntPtr data);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryWnfStateData(ref ulong stateName, IntPtr typeId, IntPtr explicitScope, out uint changeStamp, byte[] buffer, ref uint bufferSize);

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr context, IntPtr clip, MonitorProcedure procedure, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }
}

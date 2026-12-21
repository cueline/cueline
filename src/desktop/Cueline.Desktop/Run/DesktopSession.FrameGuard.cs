using System.Diagnostics;
using System.IO;
using System.Windows.Automation;

namespace Cueline.Desktop;

public partial class DesktopSession
{
    /// <summary>
    /// Starts the frame guard over the picture, as <c>"desktop": { "frameGuard": ... }</c> asks.
    /// <para>
    /// The application is every process the story named and the one that owns the window — an
    /// application's controls may belong to one process and its frame to another — and, through
    /// <see cref="ScreenWindow.Ancestors"/>, anything those start.
    /// </para>
    /// </summary>
    private void Watch(AutomationElement window, (int X, int Y) origin, int width, int height)
    {
        var mode = _options.FrameGuard ?? FrameGuards.Default;

        if (mode == FrameGuardMode.Off)
            return;

        var stage = _stage!;

        _guard = GuardOver(window, origin, width, height, mode, _log.Takes.Count, _log.TakeStartedAtMs, () => stage.Hurrying);

        // A frames-only run has no recording to stop: what it must not keep are the guide's pictures.
        var stopped = Filming
            ? "The recording was stopped and deleted"
            : "The run was stopped and the guide's pictures deleted";
        var kept = Filming ? "none of it can reach a film" : "none of them can reach the guide";

        _guard.Faulted += intrusion =>
        {
            var why = intrusion.Window == FrameGuard.Taskbar && intrusion.Process.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)
                ? $"{intrusion.Describe()}: the picture reaches down to the taskbar, which is always on top. {stopped}. " +
                  "Make the picture smaller (\"capture\" or \"zoom\" in cueline.json) or place the window higher (DesktopOptions.Top); 'cueline doctor' says whether it fits."
                : $"{intrusion.Describe()}. {stopped}, so {kept}. " +
                "Close that window — or turn on Do Not Disturb; 'cueline doctor' says whether it is on — and record again. " +
                "To record through windows like it and have the render list them instead, set " +
                "\"desktop\": { \"frameGuard\": \"warn\" } in cueline.json.";

            Interlocked.CompareExchange(ref _interruption, why, null);
            Volatile.Read(ref _recorder)?.Abort();
            stage.Interrupt(why);
        };

        _watch = GuardWatch.Start(_guard);
    }

    /// <summary>
    /// A frame guard over the picture. The application is every process the story named and the one
    /// that owns the window, and anything those start; see <see cref="Watch"/>.
    /// </summary>
    private FrameGuard GuardOver(AutomationElement window, (int X, int Y) origin, int width, int height, FrameGuardMode mode, int take, int began, Func<bool> offCamera)
    {
        var handle = new IntPtr(window.Current.NativeWindowHandle);
        var name = _options.ProcessName ?? Path.GetFileNameWithoutExtension(_options.Launch!);
        var application = Process.GetProcessesByName(name).Select(p =>
        {
            using (p)
                return p.Id;
        }).ToHashSet();

        application.Add(window.Current.ProcessId);

        return new FrameGuard(
            new WindowList(handle, _backdrop?.Window ?? IntPtr.Zero),
            new PixelRect(origin.X, origin.Y, width, height),
            mode,
            application,
            Environment.ProcessId,
            () => _log.NowMs - began,
            offCamera,
            take,
            _options.Companions);
    }
}

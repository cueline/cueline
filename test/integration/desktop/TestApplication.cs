using System.Diagnostics;
using System.IO;
using System.Windows.Automation;

using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>
/// What the tests of stills, insets and the failure picture share: the adapters' test window opened as
/// the application, in a corner of its own, and a window of another program to put over it.
/// </summary>
internal static class TestApplication
{
    // Below the corners OnTheRealDesktop and RedactionOnTheRealDesktop use, so none of them overlap.
    public const int Left = 60;
    public const int Top = 340;
    public const int Width = 480;
    public const int Height = 300;

    /// <summary>
    /// Opens the test window as a run that photographs the guide's stills into <paramref name="frames"/>
    /// — covers, light and frame guard on, nothing recorded, the pointer never moved.
    /// </summary>
    public static Task<DesktopSession> PhotographedAsync(string? frames) => DesktopSession.StartAsync(new DesktopOptions
    {
        Launch = Path.Combine(AppContext.BaseDirectory, "window", "Cueline.Adapter.Window.exe"),
        Width = Width,
        Height = Height,
        Left = Left,
        Top = Top,
        FramesFolder = frames,
        Tempo = Tempo.Fast,
        Highlight = Highlight.None,
        FrameGuard = FrameGuardMode.Warn,
    });

    /// <summary>The window's one label, "a window".</summary>
    public static AutomationElement Label(DesktopSession session)
        => session.Stage.Window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, "a window"))
            ?? throw new InvalidOperationException("The test window has no label.");

    /// <summary>A folder of its own under the temporary folder, for one test.</summary>
    public static string Folder() => Path.Combine(Path.GetTempPath(), "cueline-desktop-tests", Guid.NewGuid().ToString("N"));

    /// <summary>The width and height a PNG says it has.</summary>
    public static (int Width, int Height) SizeOf(string png)
    {
        var picture = InsetPicture.FromPng(File.ReadAllBytes(png));

        return (picture.Width, picture.Height);
    }

    public static void SkipUnlessTheDesktopIsFree()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("There is no Windows desktop on this system.");

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUELINE_SHARED_DESKTOP")))
            Assert.Skip("CUELINE_SHARED_DESKTOP is set: somebody is working on this desktop.");
    }

    /// <summary>
    /// A window of another program, put on top of everything over a rectangle of the screen: the
    /// adapters' test window, run from a copy under another name — so it is neither this process nor
    /// the application the session opened.
    /// </summary>
    public sealed class Intruder : IDisposable
    {
        public const string ProcessName = "Cueline.Test.PictureIntruder";

        private static readonly IntPtr TopMost = new(-1);
        private const uint NoActivate = 0x0010;

        private readonly Process process;

        public Intruder(int x, int y, int width, int height)
        {
            var folder = Path.Combine(AppContext.BaseDirectory, "window");
            var copy = Path.Combine(folder, $"{ProcessName}.exe");

            if (!File.Exists(copy))
                File.Copy(Path.Combine(folder, "Cueline.Adapter.Window.exe"), copy);

            foreach (var stale in Process.GetProcessesByName(ProcessName))
            {
                stale.Kill();
                stale.WaitForExit(5000);
                stale.Dispose();
            }

            // Started through a cmd that exits at once, so the window's process is no descendant of
            // this one: the frame guard lets the windows of a run's own children be, and a child of
            // the test would never count as another program.
            using (var launcher = Process.Start(new ProcessStartInfo("cmd.exe", $"/c start \"\" \"{copy}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            }) ?? throw new InvalidOperationException("The intruding window did not start."))
                launcher.WaitForExit(15_000);

            var until = Stopwatch.StartNew();
            Process? started = null;

            while (until.ElapsedMilliseconds < 15_000)
            {
                started ??= Process.GetProcessesByName(ProcessName).FirstOrDefault();
                started?.Refresh();

                if (started is { MainWindowHandle: var handle } && handle != IntPtr.Zero)
                    break;

                Thread.Sleep(50);
            }

            process = started ?? throw new InvalidOperationException("The intruding window did not start.");

            Native.MoveWindow(process.MainWindowHandle, x, y, width, height, true);
            Native.SetWindowPos(process.MainWindowHandle, TopMost, 0, 0, 0, 0, Native.OrderOnly | NoActivate);
        }

        public void Dispose()
        {
            if (!process.HasExited)
            {
                process.Kill();
                process.WaitForExit(5000);
            }

            process.Dispose();
        }
    }
}

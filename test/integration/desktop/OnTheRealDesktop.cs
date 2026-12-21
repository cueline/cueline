using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

using Cueline.Desktop;

using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>
/// The frame guard and the light on the real Windows desktop: real windows of real programs, the real
/// z-order, the real compositor. Each test opens its windows in a corner for a few seconds and never
/// moves the pointer; one films a few seconds of a small test window.
/// <para>
/// Skipped off Windows, and where the desktop is shared with somebody working on it — set
/// <c>CUELINE_SHARED_DESKTOP</c> — because the windows come up on top of whatever they are doing.
/// </para>
/// </summary>
[Trait("Category", "Desktop")]
public sealed class OnTheRealDesktop
{
    private const int Left = 60;
    private const int Top = 60;
    private const int Width = 320;
    private const int Height = 200;

    /// <summary>
    /// Why: everything the guard decides rests on reading the screen right — EnumWindows' z-order, a
    /// window's frame, its process. A made-up screen cannot prove that; a real window opened over a
    /// real "application" window can. It must be seen within moments of appearing, named by its title
    /// and program, and not before it appears.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_window_opened_over_the_application_is_caught_by_name()
    {
        SkipUnlessTheDesktopIsFree();

        // The "application": a window Cueline knows only by its handle, as it knows a real one.
        using var application = Card.Show(Left, Top, Width, Height, (0x20, 0x40, 0x80));
        var clock = Stopwatch.StartNew();
        var guard = new FrameGuard(
            new WindowList(application.Window),
            new PixelRect(Left, Top, Width, Height),
            FrameGuardMode.Warn,
            new HashSet<int>(),
            Environment.ProcessId,
            () => (int)clock.ElapsedMilliseconds);

        using (GuardWatch.Start(guard))
        {
            await Task.Delay(300, TestContext.Current.CancellationToken);

            Assert.DoesNotContain(guard.Intrusions, i => i.Window == Intruder.Title);

            using (new Intruder(Left + 60, Top + 40, 240, 150))
            {
                var until = Stopwatch.StartNew();

                while (!guard.Intrusions.Any(i => i.Window == Intruder.Title) && until.ElapsedMilliseconds < 3000)
                    await Task.Delay(50, TestContext.Current.CancellationToken);
            }
        }

        var caught = Assert.Single(guard.Intrusions, i => i.Window == Intruder.Title);

        Assert.Equal($"{Intruder.ProcessName}.exe", caught.Process);
        Assert.False(caught.Notification);
    }

    /// <summary>
    /// Why: "dim" on a desktop is a window over the picture, and only the screen itself can show that
    /// it darkens what is under it by the browser's 45 % while leaving the target clear — and lets the
    /// light fade away again when released.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_dim_light_darkens_the_picture_but_not_the_target()
    {
        SkipUnlessTheDesktopIsFree();

        using var white = Card.Show(Left, Top, Width, Height, (0xFF, 0xFF, 0xFF));

        await Task.Delay(200, TestContext.Current.CancellationToken);

        using (var look = new DesktopLook(Highlight.Dim, Left, Top, Width, Height))
        {
            look.Light(new TargetBox(120, 70, 80, 40));
            await Task.Delay(LightPicture.GlideMs + 300, TestContext.Current.CancellationToken);

            var dimmed = Screen(Left + 20, Top + 20);
            var lit = Screen(Left + 160, Top + 90);

            // White under 45 % black is 255 × 0.55 ≈ 140.
            Assert.InRange(dimmed, 125, 155);
            Assert.InRange(lit, 245, 255);

            look.Release();
            await Task.Delay(LightPicture.GlideMs + 300, TestContext.Current.CancellationToken);

            Assert.InRange(Screen(Left + 20, Top + 20), 245, 255);
        }
    }

    /// <summary>
    /// Why: the promise is end to end — a window that comes up over a filmed take stops
    /// the run with a message naming it, and nothing of the recording is left to reach a film. Only a
    /// real take, with ffmpeg recording and a real window opened over it, can show all three together.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_filmed_take_is_stopped_and_deleted_when_a_window_comes_over_it()
    {
        SkipUnlessTheDesktopIsFree();
        SkipUnlessFfmpegRuns();

        var videos = Path.Combine(Path.GetTempPath(), "cueline-desktop-tests", Guid.NewGuid().ToString("N"));
        var session = await DesktopSession.StartAsync(new DesktopOptions
        {
            Launch = Path.Combine(AppContext.BaseDirectory, "window", "Cueline.Adapter.Window.exe"),
            Width = 480,
            Height = 300,
            Left = Left,
            Top = Top,
            VideoDirectory = videos,
            SlateHold = TimeSpan.FromMilliseconds(1500),
            Tempo = Tempo.Fast,
            Highlight = Highlight.None,
            FrameGuard = FrameGuardMode.Fail,
        });

        CuelineException stopped;

        try
        {
            stopped = await Assert.ThrowsAsync<CuelineException>(() => session.PlayAsync(
            [
                Step.Do(async () =>
                {
                    using (new Intruder(Left + 120, Top + 90, 240, 150))
                        await Task.Delay(1000, TestContext.Current.CancellationToken);
                }),
                Step.Still(),
            ]));
        }
        finally
        {
            await session.DisposeAsync();
        }

        try
        {
            Assert.StartsWith(
                $"Window '{Intruder.Title}' ({Intruder.ProcessName}.exe) appeared over the recording at 00:",
                stopped.Message,
                StringComparison.Ordinal);
            Assert.Equal(stopped.Message, session.Interruption);
            Assert.Empty(Directory.Exists(videos) ? Directory.GetFiles(videos, "*", SearchOption.AllDirectories) : []);
        }
        finally
        {
            if (Directory.Exists(videos))
                Directory.Delete(videos, recursive: true);
        }
    }

    private static void SkipUnlessFfmpegRuns()
    {
        try
        {
            using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg", "-version")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            });

            ffmpeg?.StandardOutput.ReadToEnd();
            ffmpeg?.WaitForExit();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Assert.Skip("ffmpeg is not installed, so there is nothing to film with.");
        }
    }

    private static void SkipUnlessTheDesktopIsFree()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("There is no Windows desktop on this system.");

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUELINE_SHARED_DESKTOP")))
            Assert.Skip("CUELINE_SHARED_DESKTOP is set: somebody is working on this desktop.");
    }

    /// <summary>The red channel of one pixel of the screen as the compositor shows it, layered windows included.</summary>
    private static int Screen(int x, int y)
    {
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bitmap = CreateCompatibleBitmap(screen, 1, 1);
        var previous = SelectObject(memory, bitmap);

        try
        {
            BitBlt(memory, 0, 0, 1, 1, screen, x, y, SourceCopy | CaptureLayered);

            return (int)(GetPixel(memory, 0, 0) & 0xFF);
        }
        finally
        {
            SelectObject(memory, previous);
            DeleteObject(bitmap);
            DeleteDC(memory);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    private const uint SourceCopy = 0x00CC0020;
    private const uint CaptureLayered = 0x40000000;

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr context);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr context);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr context, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr context, IntPtr item);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint operation);

    [DllImport("gdi32.dll")]
    private static extern uint GetPixel(IntPtr context, int x, int y);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr context);

    /// <summary>
    /// A window of another program, put on top of everything over a rectangle of the screen: the
    /// adapters' test window, run from a copy under another name — so it is neither this process
    /// (whose windows the guard always lets be) nor the application a filmed take opens.
    /// </summary>
    private sealed class Intruder : IDisposable
    {
        public const string Title = "cueline adapter";
        public const string ProcessName = "Cueline.Test.Intruder";

        private static readonly IntPtr TopMost = new(-1);
        private const uint NoActivate = 0x0010;

        private readonly Process process;

        public Intruder(int x, int y, int width, int height)
        {
            var folder = Path.Combine(AppContext.BaseDirectory, "window");
            var copy = Path.Combine(folder, $"{ProcessName}.exe");

            // The launcher finds the program by the name built into it, not by its own file name, so
            // a renamed copy runs the same program under a process name of its own.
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

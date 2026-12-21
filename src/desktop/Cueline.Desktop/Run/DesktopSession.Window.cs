using System.Diagnostics;
using System.IO;
using System.Windows.Automation;

namespace Cueline.Desktop;

public partial class DesktopSession
{
    /// <summary>
    /// The top-level window holding controls of the application's process.
    /// <para>
    /// Not simply the started process's main window: modern Windows applications are often started
    /// by one process, run in a second, and framed by a third. Looking for the window that contains
    /// the controls is the one rule that holds for all of them.
    /// </para>
    /// </summary>
    private AutomationElement FindWindow()
    {
        var name = _options.ProcessName ?? Path.GetFileNameWithoutExtension(_options.Launch!);
        var until = Environment.TickCount64 + (long)_options.WindowTimeout.TotalMilliseconds;

        while (Environment.TickCount64 < until)
        {
            var ids = Process.GetProcessesByName(name).Select(p =>
            {
                using (p)
                    return p.Id;
            }).ToHashSet();

            if (ids.Count > 0)
            {
                foreach (AutomationElement window in AutomationElement.RootElement.FindAll(TreeScope.Children, Condition.TrueCondition))
                {
                    if (Holds(window, ids))
                        return window;
                }
            }

            Thread.Sleep(200);
        }

        throw new CuelineException(
            $"No window of '{name}' appeared within {_options.WindowTimeout.TotalSeconds:0} s. If the program " +
            "hands over to another process, name that one in DesktopOptions.Process" +
            (_options.Window is null ? "." : $"; and check that its window's automation id is '{_options.Window}'."));
    }

    /// <summary>
    /// Whether this window is the application's. A window can vanish between being listed and being
    /// read, and on a busy desktop one always does: a splash screen closing while the application
    /// starts is no reason to give up on the application.
    /// </summary>
    private bool Holds(AutomationElement window, HashSet<int> ids)
    {
        try
        {
            if (ids.Contains(window.Current.ProcessId))
                return Ready(window);

            return ids.Any(id => window.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, id)) is not null)
                && Ready(window);
        }
        catch (ElementNotAvailableException)
        {
            return false;
        }
    }

    private bool Ready(AutomationElement window)
        => window.Current.BoundingRectangle is { IsEmpty: false, Width: > 0, Height: > 0 }
            && (_options.Window is null || window.Current.AutomationId == _options.Window);

    /// <summary>The folder to start the application in, or <c>null</c> for the current one.</summary>
    private static string? StartIn(DesktopOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.WorkingDirectory))
            return options.WorkingDirectory;

        return options.Launch is { } launch && Path.IsPathFullyQualified(launch)
            ? Path.GetDirectoryName(launch)
            : null;
    }

    /// <summary>
    /// Puts the window in front of everything, a little larger than the picture, and returns where
    /// the picture's top-left corner is.
    /// <para>
    /// Larger by <see cref="Margin"/> on every side, and the picture taken from inside it: Windows 11
    /// rounds a window's corners and draws its edge a pixel or two wider than UI Automation reports, so
    /// a picture taken edge to edge shows slivers of the desktop behind. A window that overhangs the
    /// picture leaves nothing but the application in it.
    /// </para>
    /// <para>
    /// Sized in a few passes, because Windows counts an invisible border into a window's size and UI
    /// Automation does not, and some frames round the size they are given. Each pass measures what it
    /// got and corrects by the difference.
    /// </para>
    /// </summary>
    private (int X, int Y) Place(AutomationElement window)
    {
        var handle = new IntPtr(window.Current.NativeWindowHandle);
        var (width, height) = Size;
        var wantWidth = width + (2 * Margin);
        var wantHeight = height + (2 * Margin);
        int x = _options.Left, y = _options.Top, w = wantWidth, h = wantHeight;

        for (var pass = 0; pass < 4; pass++)
        {
            Native.MoveWindow(handle, x, y, w, h, true);
            Thread.Sleep(300);

            var box = window.Current.BoundingRectangle;
            var dw = wantWidth - (int)Math.Round(box.Width);
            var dh = wantHeight - (int)Math.Round(box.Height);
            var dx = _options.Left - (int)Math.Round(box.X);
            var dy = _options.Top - (int)Math.Round(box.Y);

            if (dw == 0 && dh == 0 && dx == 0 && dy == 0)
                break;

            x += dx;
            y += dy;
            w += dw;
            h += dh;
        }

        try
        {
            window.SetFocus();
        }
        catch (InvalidOperationException)
        {
            // Some frames refuse focus through UI Automation; the foreground call below still works.
        }

        if (!Native.BringToFront(handle))
            throw new CuelineException(
                "The application's window would not come to the front, so whatever is in front would be filmed over it. " +
                "Close or minimize the window in front and record again.");

        Thread.Sleep(500);

        var placed = window.Current.BoundingRectangle;

        if (placed.Width < wantWidth - 2 || placed.Height < wantHeight - 2)
            throw new CuelineException(
                $"The window would not grow to {wantWidth}x{wantHeight}; it stayed {placed.Width}x{placed.Height}. " +
                "Ask for a smaller picture in cueline.json, or one this application allows.");

        return ((int)Math.Round(placed.X) + Margin, (int)Math.Round(placed.Y) + Margin);
    }

    /// <summary>The colour the film shows where no window of the application covers the picture.</summary>
    private static readonly (byte R, byte G, byte B) BackdropColor = (0x11, 0x0E, 0x1A);

    /// <summary>How far the window overhangs the picture on every side, in physical pixels.</summary>
    private const int Margin = 8;

    /// <summary>The picture's size, even in both directions, which every video encoder wants.</summary>
    private (int Width, int Height) Size
        => ((_options.Width ?? 1280) / 2 * 2, (_options.Height ?? 800) / 2 * 2);

    private static void Close(AutomationElement window)
    {
        try
        {
            if (window.TryGetCurrentPattern(WindowPattern.Pattern, out var pattern))
                ((WindowPattern)pattern).Close();
        }
        catch (ElementNotAvailableException)
        {
            // Already gone.
        }

        Thread.Sleep(500);
    }
}

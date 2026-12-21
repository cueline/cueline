using System.Diagnostics;
using System.Runtime.InteropServices;

using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>
/// Covering data on the real Windows desktop: the block the recorder films over a control, and the
/// frame guard leaving it alone. Opens its windows in a corner of its own for a few seconds and never
/// moves the pointer.
/// </summary>
[Trait("Category", "Desktop")]
public sealed class RedactionOnTheRealDesktop
{
    // Clear of the corner OnTheRealDesktop uses, so the two can run side by side.
    private const int Left = 460;
    private const int Top = 60;
    private const int Width = 320;
    private const int Height = 200;

    /// <summary>
    /// Why: a block is placed in the picture's own pixels, a little larger than the control it covers,
    /// and a fixed rectangle is placed as it was given — the arithmetic every desktop cover rests on.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Places_a_block_over_the_control_in_the_picture_s_own_pixels()
    {
        Assert.Equal((98, 48, 64, 34), DesktopRedactor.Bounds(new System.Windows.Rect(500, 250, 60, 30), (400, 200), null));
        Assert.Equal((10, 20, 30, 40), DesktopRedactor.Bounds(null, (400, 200), new RedactArea(10, 20, 30, 40)));
        Assert.Null(DesktopRedactor.Bounds(System.Windows.Rect.Empty, (400, 200), null));
        Assert.Null(DesktopRedactor.Bounds(null, (400, 200), null));
    }

    /// <summary>
    /// Why: what the recorder films is the screen, so the cover has to be on the screen — opaque in its
    /// colour where it is and clear everywhere else — and the frame guard must not take Cueline's own
    /// cover window for something that came up over the recording.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_a_rectangle_on_screen_without_setting_off_the_frame_guard()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("There is no Windows desktop on this system.");

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CUELINE_SHARED_DESKTOP")))
            Assert.Skip("CUELINE_SHARED_DESKTOP is set: somebody is working on this desktop.");

        using var application = Card.Show(Left, Top, Width, Height, (0xFF, 0xFF, 0xFF));
        var clock = Stopwatch.StartNew();
        var guard = new FrameGuard(
            new WindowList(application.Window),
            new PixelRect(Left, Top, Width, Height),
            FrameGuardMode.Warn,
            new HashSet<int>(),
            Environment.ProcessId,
            () => (int)clock.ElapsedMilliseconds);

        using (GuardWatch.Start(guard))
        using (var redactor = new DesktopRedactor(() => throw new InvalidOperationException("No window."), () => (Left, Top), Width, Height, new RedactLook(RedactLook.Box, "#ff0000", [], [], [])))
        {
            await redactor.AddAsync([Redaction.Rectangle(40, 40, 80, 30)]);
            await Task.Delay(500, TestContext.Current.CancellationToken);

            Assert.Equal((255, 0, 0), Pixel(Left + 80, Top + 55));
            Assert.Equal((255, 255, 255), Pixel(Left + 200, Top + 150));
            Assert.Equal(1, redactor.Places);
        }

        Assert.Empty(guard.Intrusions);
    }

    /// <summary>One pixel of the screen as the compositor shows it, layered windows included.</summary>
    private static (int R, int G, int B) Pixel(int x, int y)
    {
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bitmap = CreateCompatibleBitmap(screen, 1, 1);
        var previous = SelectObject(memory, bitmap);

        try
        {
            BitBlt(memory, 0, 0, 1, 1, screen, x, y, SourceCopy | CaptureLayered);

            var colour = GetPixel(memory, 0, 0);

            return ((int)(colour & 0xFF), (int)((colour >> 8) & 0xFF), (int)((colour >> 16) & 0xFF));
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
}

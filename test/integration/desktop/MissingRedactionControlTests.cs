using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

using Cueline.Desktop;

using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>A control the story asks to cover that is not there.</summary>
[Trait("Category", "Desktop")]
public sealed class MissingRedactionControlTests
{
    /// <summary>
    /// Why: ById and ByName give up with an error; a recording must not be lost to it, and the control
    /// has to be named afterwards. Opens only the clear cover window.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Is_reported_and_does_not_stop_the_recording()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("There is no Windows desktop on this system.");

        using var redactor = new DesktopRedactor(() => throw new InvalidOperationException("No window."), () => (0, 0), 100, 100, look: null);

        await redactor.AddAsync(
            [Redaction.Element(() => throw new CuelineException("Gave up waiting."))],
            TestContext.Current.CancellationToken, "step 2");
        await redactor.RefreshAsync(TestContext.Current.CancellationToken);

        var missing = Assert.Single(redactor.Missing);

        Assert.Equal(("named by .Redact(() => ...)", "step 2"), (missing.Selector, missing.From));
    }

    /// <summary>
    /// Why: a control that turns up in the middle of a run holds data like any other, so it has to be
    /// covered soon after it appears, without the window changing. Opens a small window of its own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Is_covered_soon_after_it_appears()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        using var application = new Form();
        var (x, y) = application.Centre("later");
        application.Show("later", false);

        using var redactor = Red(application);

        await redactor.AddAsync([Redaction.AutomationId("later")], TestContext.Current.CancellationToken);
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.NotEqual(Cover, Pixel(x, y));

        application.Show("later", true);
        var waited = Stopwatch.StartNew();

        while (Pixel(x, y) != Cover && waited.ElapsedMilliseconds < 3000)
            await Task.Delay(5, TestContext.Current.CancellationToken);

        TestContext.Current.TestOutputHelper?.WriteLine($"Covered {waited.ElapsedMilliseconds} ms after it appeared.");

        Assert.InRange(waited.ElapsedMilliseconds, 0, 499);
        Assert.Empty(redactor.Missing);
    }

    /// <summary>
    /// Why: looking for what is not there must neither take away nor delay the covers of what is, and
    /// each control never found is named once, however many times it was looked for.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Does_not_leave_the_others_uncovered_and_is_named_once()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        using var application = new Form();
        var (x, y) = application.Centre("present");
        var looked = 0;

        using var redactor = Red(application);

        // The second lookup is slow, as one on a large window is.
        await redactor.AddAsync(
            [
                Redaction.AutomationId("no-such-control"),
                Redaction.Element(() => { Interlocked.Increment(ref looked); Thread.Sleep(200); throw new CuelineException("Gave up waiting."); }),
                Redaction.AutomationId("present"),
            ],
            TestContext.Current.CancellationToken, "step 2");

        var samples = 0;
        var bare = 0;
        var watched = Stopwatch.StartNew();

        while (watched.ElapsedMilliseconds < 1500)
        {
            samples++;

            if (Pixel(x, y) != Cover)
                bare++;

            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        TestContext.Current.TestOutputHelper?.WriteLine($"{bare} of {samples} samples without the cover, {looked} lookups.");

        Assert.Equal(0, bare);
        Assert.True(samples > 20 && Volatile.Read(ref looked) > 2, $"{samples} samples, {looked} lookups.");
        Assert.Equal(1, redactor.Places);
        Assert.Equal(
            ["with automation id 'no-such-control'", "named by .Redact(() => ...)"],
            redactor.Missing.Select(missing => missing.Selector));
    }

    private static readonly (int R, int G, int B) Cover = (255, 0, 0);

    private static DesktopRedactor Red(Form application)
        => new(() => application.Element, () => (0, 0), 4000, 4000, new RedactLook(RedactLook.Box, "#ff0000", [], [], []));

    /// <summary>A white window on a thread of its own, with two buttons that can be taken away and put back.</summary>
    private sealed class Form : IDisposable
    {
        private readonly Dictionary<string, Button> buttons = [];
        private readonly Thread thread;
        private Window window = null!;
        private IntPtr handle;

        public Form()
        {
            using var shown = new ManualResetEventSlim();

            thread = new Thread(() =>
            {
                var canvas = new Canvas { Background = Brushes.White };

                foreach (var (id, top) in new[] { ("present", 20), ("later", 90) })
                {
                    var button = new Button { Content = id, Width = 120, Height = 40 };
                    AutomationProperties.SetAutomationId(button, id);
                    Canvas.SetLeft(button, 20);
                    Canvas.SetTop(button, top);
                    canvas.Children.Add(button);
                    buttons[id] = button;
                }

                window = new Window
                {
                    Left = TestApplication.Left,
                    Top = TestApplication.Top,
                    Width = 260,
                    Height = 200,
                    Topmost = true,
                    ShowActivated = false,
                    Content = canvas,
                };
                window.ContentRendered += (_, _) => shown.Set();
                window.Show();
                handle = new WindowInteropHelper(window).Handle;
                Dispatcher.Run();
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            Assert.True(shown.Wait(TimeSpan.FromSeconds(10)), "The test window did not come up.");
        }

        public AutomationElement Element => AutomationElement.FromHandle(handle);

        /// <summary>The middle of a button on the screen, read the way the redactor reads it.</summary>
        public (int X, int Y) Centre(string id)
        {
            var bounds = Element.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id))
                .Current.BoundingRectangle;

            return ((int)(bounds.X + (bounds.Width / 2)), (int)(bounds.Y + (bounds.Height / 4)));
        }

        public void Show(string id, bool visible) => window.Dispatcher.Invoke(() =>
        {
            buttons[id].Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            window.UpdateLayout();
        });

        public void Dispose()
        {
            window.Dispatcher.Invoke(window.Close);
            window.Dispatcher.InvokeShutdown();
            thread.Join(TimeSpan.FromSeconds(5));
        }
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

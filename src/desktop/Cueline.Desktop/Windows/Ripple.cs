namespace Cueline.Desktop;

/// <summary>
/// The <see cref="ClickMark"/> on a desktop: a small window over the point that was pressed, playing
/// the ring and closing again.
/// <para>
/// A browser draws the ring into the page. A desktop application cannot be asked to, so — like the
/// <see cref="Card"/> — it is a window of its own: layered so it can be partly transparent, never
/// activated, transparent to the mouse and above everything. ffmpeg records the screen, so it records
/// the ring. Each click gets its own short-lived window on its own thread, so a press never waits for
/// the animation and two quick clicks each get a ring.
/// </para>
/// </summary>
internal static class Ripple
{
    private const string ClassName = "CuelineRipple";

    /// <summary>Plays the mark centred on this point of the screen, in physical pixels, without waiting for it.</summary>
    public static void Show(int x, int y, ClickMark mark)
    {
        if (!mark.Shown)
            return;

        new Thread(() => Play(x, y, mark)) { IsBackground = true, Name = "Cueline click mark" }.Start();
    }

    private static void Play(int x, int y, ClickMark mark)
    {
        var size = mark.Size;
        var (left, top) = (x - (size / 2), y - (size / 2));

        using var window = LayeredWindow.Create(ClassName, left, top, size, size);

        if (window is null)
            return;

        var clock = System.Diagnostics.Stopwatch.StartNew();

        while (clock.ElapsedMilliseconds < ClickRipple.DurationMs)
        {
            ClickRipple.Draw(mark, clock.Elapsed.TotalMilliseconds, window.Pixels);
            window.Commit();
            window.Present(left, top, byte.MaxValue);

            LayeredWindow.PumpMessages();
            Thread.Sleep(LayeredWindow.FrameMs);
        }
    }
}

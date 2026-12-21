using System.Diagnostics;

namespace Cueline.Desktop;

/// <summary>
/// The light on a desktop: one window over the recorded picture, drawing the dim sheet or the
/// outline that <see cref="LightPicture"/> describes — what <c>look.js</c> draws into a page.
/// <para>
/// Like the click ring and the clapperboard, a window of its own, because a desktop application
/// cannot be asked to draw it: layered so it can be partly transparent, above everything, never
/// activated, and transparent to the mouse — the sheet must not swallow the click it is
/// illustrating. It belongs to the story's own process, so the frame guard lets it be.
/// </para>
/// <para>
/// Its own thread, which animates: the light fades in, glides from one target to the next and
/// fades out over <see cref="LightPicture.GlideMs"/>, eased like the browser's. Nothing waits for
/// it — a step lights its target and moves on, exactly as it does in a browser.
/// </para>
/// </summary>
internal sealed class DesktopLook : IDisposable
{
    private const string ClassName = "CuelineLight";

    private readonly Highlight _style;
    private readonly OutlineLook _outline;
    private readonly int _left;
    private readonly int _top;
    private readonly int _width;
    private readonly int _height;
    private readonly Thread _thread;
    private readonly object _gate = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    // What the light is doing, on the clock above. Written by the caller, read by the thread.
    private Fade _opacity = new(0, 0, 0, 0);
    private (TargetBox From, TargetBox To, long At) _hole;
    private bool _lit;
    private long _fadeOutAt = long.MaxValue;
    private int _fadeOutMs;
    private bool _closing;

    /// <summary>
    /// Puts a light over this rectangle of the screen, in physical pixels — unlit until asked — drawing
    /// the outline as <paramref name="outline"/> says (<see cref="OutlineLook.Default"/> when <c>null</c>).
    /// </summary>
    public DesktopLook(Highlight style, int left, int top, int width, int height, OutlineLook? outline = null)
    {
        _style = style;
        _outline = outline ?? OutlineLook.Default;
        _left = left;
        _top = top;
        _width = width;
        _height = height;

        _thread = new Thread(Run) { IsBackground = true, Name = "Cueline light" };
        _thread.Start();
    }

    /// <summary>Lights this box of the picture, in the picture's own pixels.</summary>
    public void Light(TargetBox target)
    {
        if (_style == Highlight.None)
            return;

        lock (_gate)
        {
            var now = _clock.ElapsedMilliseconds;

            if (_style == Highlight.Outline)
            {
                // Placed, not glided: a frame travelling between targets lands on a handful of frames
                // and reads as stutter. It appears, holds and goes.
                _hole = (target, target, now);
                _opacity = new Fade(0, 1, now, LightPicture.OutlineInMs);
                _fadeOutAt = now + LightPicture.OutlineInMs + _outline.HoldMs;
                _fadeOutMs = _outline.FadeMs;
                return;
            }

            // The first light is placed where it is wanted; every later one glides from where the
            // last one was, which is what the browser's does too — the sheet keeps its size when it
            // fades, so the next light grows out of the last rather than out of a corner.
            var from = _lit ? Current(now) : target;

            _hole = (from, target, now);
            _opacity = new Fade(_opacity.At(now), 1, now, LightPicture.GlideMs);
            _lit = true;
        }
    }

    /// <summary>Fades the light away. The hole stays where it is, for the next light to glide from.</summary>
    public void Release()
    {
        lock (_gate)
        {
            var now = _clock.ElapsedMilliseconds;

            _fadeOutAt = long.MaxValue;
            _opacity = new Fade(_opacity.At(now), 0, now, _style == Highlight.Outline ? _outline.FadeMs : LightPicture.GlideMs);
        }
    }

    /// <summary>
    /// The target was clicked. An outline goes at once, and quickly; the dim sheet stays until the
    /// step lets go of it, as in the browser.
    /// </summary>
    public void Clicked()
    {
        if (_style != Highlight.Outline)
            return;

        lock (_gate)
        {
            var now = _clock.ElapsedMilliseconds;

            _fadeOutAt = long.MaxValue;
            _opacity = new Fade(_opacity.At(now), 0, now, LightPicture.OutlineClickOutMs);
        }
    }

    /// <summary>Takes the window down and waits for it to go.</summary>
    public void Dispose()
    {
        lock (_gate)
            _closing = true;

        _thread.Join(TimeSpan.FromSeconds(5));
    }

    private TargetBox Current(long now)
    {
        var t = LightPicture.EaseOut((now - _hole.At) / (double)LightPicture.GlideMs);
        var (from, to, _) = _hole;

        return new TargetBox(
            from.X + ((to.X - from.X) * t),
            from.Y + ((to.Y - from.Y) * t),
            from.Width + ((to.Width - from.Width) * t),
            from.Height + ((to.Height - from.Height) * t));
    }

    private void Run()
    {
        using var window = LayeredWindow.Create(ClassName, _left, _top, _width, _height);

        if (window is null)
            return;

        TargetBox? drawn = null;
        var shownAlpha = -1;

        while (true)
        {
            TargetBox box;
            double alpha;

            lock (_gate)
            {
                if (_closing)
                    break;

                var now = _clock.ElapsedMilliseconds;

                if (now >= _fadeOutAt)
                {
                    _opacity = new Fade(_opacity.At(now), 0, now, _fadeOutMs);
                    _fadeOutAt = long.MaxValue;
                }

                box = Current(now);
                alpha = _opacity.At(now);
            }

            var level = (int)Math.Round(alpha * byte.MaxValue);

            if (level > 0 && drawn != box)
            {
                if (_style == Highlight.Outline)
                    LightPicture.Outline(_width, _height, box, window.Pixels, _outline);
                else
                    LightPicture.Dim(_width, _height, box, window.Pixels);

                window.Commit();
                drawn = box;
                shownAlpha = -1;
            }

            if (drawn is not null && level != shownAlpha)
            {
                window.Present(_left, _top, (byte)level);
                shownAlpha = level;
            }

            LayeredWindow.PumpMessages();
            Thread.Sleep(LayeredWindow.FrameMs);
        }
    }

    /// <summary>An opacity on its way from one value to another, eased like the browser's.</summary>
    private readonly record struct Fade(double From, double To, long Start, int Ms)
    {
        public double At(long now)
            => Ms <= 0 ? To : From + ((To - From) * LightPicture.EaseOut((now - Start) / (double)Ms));
    }
}

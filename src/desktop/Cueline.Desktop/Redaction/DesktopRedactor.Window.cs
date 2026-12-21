using Cueline.Artifacts;

namespace Cueline.Desktop;

internal partial class DesktopRedactor
{
    /// <summary>The window and its own frame loop, as <see cref="DesktopLook"/> runs the light's.</summary>
    private void Paint()
    {
        var (left, top) = _origin();

        using var window = LayeredWindow.Create(ClassName, left, top, _width, _height);

        if (window is null)
        {
            _failed = true;
            _started.Set();
            return;
        }

        var drawn = -1;

        while (!_stopping.IsCancellationRequested)
        {
            (int X, int Y, int Width, int Height)[] now;
            (int X, int Y) corner;
            int current;

            lock (_gate)
            {
                now = _blocks;
                corner = _at;
                current = _version;
            }

            if (current != drawn)
            {
                Draw(now, window.Pixels);
                window.Commit();

                if (window.Present(corner.X, corner.Y, byte.MaxValue))
                    _started.Set();

                drawn = current;
                _painted = current;
            }

            // Above the light, which is topmost too and may have come up later.
            Native.SetWindowPos(window.Handle, TopMost, 0, 0, 0, 0, Native.OrderOnly);

            LayeredWindow.PumpMessages();
            Thread.Sleep(LayeredWindow.FrameMs);
        }
    }

    /// <summary>Opaque where a block is, clear everywhere else, in premultiplied ARGB.</summary>
    private void Draw((int X, int Y, int Width, int Height)[] now, int[] pixels)
    {
        Array.Clear(pixels);

        foreach (var (x, y, w, h) in now)
        {
            var x0 = Math.Clamp(x, 0, _width);
            var y0 = Math.Clamp(y, 0, _height);
            var x1 = Math.Clamp(x + w, 0, _width);
            var y1 = Math.Clamp(y + h, 0, _height);

            for (var row = y0; row < y1; row++)
                Array.Fill(pixels, _colour, (row * _width) + x0, x1 - x0);
        }
    }

    /// <summary>
    /// The cover's colour as a pixel. <c>#rgb</c> as well as <c>#rrggbb</c>: <see cref="RedactLook"/> is
    /// public, and a short colour read as six digits would come out a different colour altogether.
    /// </summary>
    private static int Argb(string color)
    {
        var (r, g, b) = HexColor.Required(color, "look.redact.color");

        return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
    }
}

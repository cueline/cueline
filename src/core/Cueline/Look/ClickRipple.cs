namespace Cueline;

/// <summary>
/// The ring of a <see cref="ClickMark"/>, frame by frame, as pixels — for a run that has no browser to
/// draw it with CSS. Two rings, the second a little behind the first, each widening and fading.
/// </summary>
internal static class ClickRipple
{
    /// <summary>How long one ring takes to widen and fade.</summary>
    public const int RingMs = 640;

    /// <summary>How far behind the first ring the second one starts.</summary>
    public const int SecondRingMs = 150;

    /// <summary>How long the whole mark is on screen.</summary>
    public const int DurationMs = RingMs + SecondRingMs;

    /// <summary>
    /// Draws the mark as it looks <paramref name="elapsedMs"/> after the press into a square of
    /// <c>mark.Size</c> pixels: premultiplied BGRA, one <see cref="int"/> per pixel, row by row —
    /// what a layered window takes as it is.
    /// </summary>
    public static void Draw(ClickMark mark, double elapsedMs, int[] pixels)
    {
        var size = mark.Size;
        if (pixels.Length != size * size)
            throw new ArgumentException($"Expected {size * size} pixels for a {size}-pixel mark.", nameof(pixels));

        Array.Clear(pixels);

        var centre = (size - 1) / 2.0;
        var stroke = Math.Max(2.0, size / 22.0);
        var reach = (size / 2.0) - (stroke / 2.0) - 1;

        Span<(double Radius, double Alpha)> rings = stackalloc (double, double)[2];
        rings[0] = Ring(elapsedMs, reach);
        rings[1] = Ring(elapsedMs - SecondRingMs, reach);

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var distance = Math.Sqrt(((x - centre) * (x - centre)) + ((y - centre) * (y - centre)));
                double coverage = 0;

                foreach (var (radius, alpha) in rings)
                {
                    if (alpha <= 0)
                        continue;

                    // The ring itself, its edges smoothed over a pixel; inside it a faint disc.
                    var line = Math.Clamp((stroke / 2.0) + 0.5 - Math.Abs(distance - radius), 0, 1) * alpha;
                    var disc = Math.Clamp(radius - distance + 0.5, 0, 1) * alpha * 0.22;
                    coverage = Over(coverage, Math.Max(line, disc));
                }

                if (coverage <= 0)
                    continue;

                var a = (int)Math.Round(coverage * 255);
                pixels[(y * size) + x] =
                    (a << 24) | ((mark.R * a / 255) << 16) | ((mark.G * a / 255) << 8) | (mark.B * a / 255);
            }
        }
    }

    /// <summary>A ring <paramref name="ms"/> after it started: how wide, and how strong.</summary>
    private static (double Radius, double Alpha) Ring(double ms, double reach)
    {
        if (ms < 0 || ms >= RingMs)
            return (0, 0);

        var t = ms / RingMs;
        var eased = 1 - Math.Pow(1 - t, 3);

        return (reach * (0.15 + (0.85 * eased)), 0.95 * (1 - t));
    }

    private static double Over(double below, double above) => above + (below * (1 - above));
}

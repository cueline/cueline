namespace Cueline;

/// <summary>
/// The light a desktop story shines on what a step touches, drawn as pixels — the same two looks
/// the browser draws with CSS in <c>look.js</c>, measured from it so a desktop film and a web film
/// of one product look like one product.
/// <para>
/// <b>Dim</b>: a sheet of black at 45 % over the picture with a hole round the target, padded by six
/// pixels and rounded by eight — <c>box-shadow: 0 0 0 9999px rgba(0,0,0,.45)</c> on a box with
/// <c>border-radius: 8px</c>. <b>Outline</b>: a frame round the padded box — red and three pixels wide
/// unless <c>look.outline</c> says otherwise (see <see cref="OutlineLook"/>) — rounded by ten, with a
/// faint glow of its colour four pixels outside it and a faint wash of it inside.
/// </para>
/// <para>
/// Pure arithmetic on an array, so it is tested without a screen. A desktop draws it into a layered
/// window over the picture; the window's own opacity does the fading.
/// </para>
/// </summary>
internal static class LightPicture
{
    /// <summary>How dark the sheet is: <c>rgba(0,0,0,.45)</c>.</summary>
    public const double DimOpacity = 0.45;

    /// <summary>How far the light reaches past the element. Tight to the edge reads as a rendering fault.</summary>
    public const int Pad = 6;

    /// <summary>The roundness of the hole in the sheet.</summary>
    public const double DimRadius = 8;

    /// <summary>How long the light takes to fade in or out, and to glide from one target to the next.</summary>
    public const int GlideMs = 260;

    /// <summary>The roundness of the outline's frame.</summary>
    public const double OutlineRadius = 10;

    /// <summary>The glow's width, outside the frame.</summary>
    public const double OutlineGlow = 4;

    /// <summary>A beat for the frame to appear in.</summary>
    public const int OutlineInMs = 160;

    /// <summary>
    /// How fast the frame goes once the target is clicked: a frame still standing round a control
    /// that has changed reads as a late echo.
    /// </summary>
    public const int OutlineClickOutMs = 120;

    /// <summary>
    /// Draws the dim sheet with a hole round <paramref name="target"/> into <paramref name="pixels"/>:
    /// premultiplied BGRA, top row first, as <c>UpdateLayeredWindow</c> takes it.
    /// </summary>
    /// <param name="width">The picture's width.</param>
    /// <param name="height">The picture's height.</param>
    /// <param name="target">The element's box, in the picture's pixels, before padding.</param>
    /// <param name="pixels">Where to draw: <paramref name="width"/> × <paramref name="height"/>.</param>
    public static void Dim(int width, int height, TargetBox target, int[] pixels)
    {
        Check(width, height, pixels);

        var sheet = (int)Math.Round(DimOpacity * 255);
        var hole = Padded(target, Pad);

        // Black, premultiplied, is the alpha and nothing else.
        Array.Fill(pixels, sheet << 24);

        var (fromX, toX) = Span(hole.X, hole.Width, width);
        var (fromY, toY) = Span(hole.Y, hole.Height, height);

        for (var y = fromY; y < toY; y++)
        {
            for (var x = fromX; x < toX; x++)
            {
                var inside = Coverage(x, y, hole, DimRadius);

                if (inside > 0)
                    pixels[(y * width) + x] = (int)Math.Round(sheet * (1 - inside)) << 24;
            }
        }
    }

    /// <summary>
    /// Draws the outline round <paramref name="target"/> into <paramref name="pixels"/>, transparent
    /// everywhere else: premultiplied BGRA, top row first.
    /// </summary>
    public static void Outline(int width, int height, TargetBox target, int[] pixels)
        => Outline(width, height, target, pixels, OutlineLook.Default);

    /// <summary>
    /// Draws the outline round <paramref name="target"/> into <paramref name="pixels"/> in the colour and
    /// width <paramref name="look"/> gives, transparent everywhere else: premultiplied BGRA, top row first.
    /// </summary>
    public static void Outline(int width, int height, TargetBox target, int[] pixels, OutlineLook look)
    {
        ArgumentNullException.ThrowIfNull(look);
        Check(width, height, pixels);

        Array.Clear(pixels);

        var border = (double)look.WidthPx;
        var frame = Padded(target, Pad);
        var inner = Padded(frame, -border);
        var glow = Padded(frame, OutlineGlow);

        var (fromX, toX) = Span(glow.X, glow.Width, width);
        var (fromY, toY) = Span(glow.Y, glow.Height, height);

        for (var y = fromY; y < toY; y++)
        {
            for (var x = fromX; x < toX; x++)
            {
                var inFrame = Coverage(x, y, frame, OutlineRadius);
                var inInner = Coverage(x, y, inner, OutlineRadius - border);
                var inGlow = Coverage(x, y, glow, OutlineRadius + OutlineGlow);

                var alpha = (inFrame * ((0.95 * (1 - inInner)) + (0.06 * inInner))) + (0.20 * inGlow * (1 - inFrame));

                if (alpha <= 0)
                    continue;

                pixels[(y * width) + x] = Premultiplied(alpha, look);
            }
        }
    }

    /// <summary>
    /// CSS's <c>ease-out</c> — <c>cubic-bezier(0, 0, .58, 1)</c> — which the browser's light moves
    /// and fades with.
    /// </summary>
    public static double EaseOut(double t)
    {
        if (t <= 0)
            return 0;

        if (t >= 1)
            return 1;

        // The curve is given as x(s), y(s); find the s whose x is t, then read its y.
        const double x1 = 0, x2 = 0.58;
        var s = t;

        for (var i = 0; i < 8; i++)
        {
            var x = Bezier(s, x1, x2) - t;
            var slope = BezierSlope(s, x1, x2);

            if (Math.Abs(x) < 1e-6 || Math.Abs(slope) < 1e-6)
                break;

            s = Math.Clamp(s - (x / slope), 0, 1);
        }

        return Bezier(s, 0, 1);
    }

    private static double Bezier(double s, double p1, double p2)
        => (3 * (1 - s) * (1 - s) * s * p1) + (3 * (1 - s) * s * s * p2) + (s * s * s);

    private static double BezierSlope(double s, double p1, double p2)
        => (3 * (1 - s) * (1 - s) * p1) + (6 * (1 - s) * s * (p2 - p1)) + (3 * s * s * (1 - p2));

    private static int Premultiplied(double alpha, OutlineLook look)
    {
        var a = Math.Clamp(alpha, 0, 1);

        return ((int)Math.Round(a * 255) << 24)
            | ((int)Math.Round(look.R * a) << 16)
            | ((int)Math.Round(look.G * a) << 8)
            | (int)Math.Round(look.B * a);
    }

    private static TargetBox Padded(TargetBox box, double by)
        => new(box.X - by, box.Y - by, Math.Max(0, box.Width + (2 * by)), Math.Max(0, box.Height + (2 * by)));

    /// <summary>The pixels a box touches, clipped to the picture.</summary>
    private static (int From, int To) Span(double start, double length, int size)
        => (Math.Clamp((int)Math.Floor(start), 0, size), Math.Clamp((int)Math.Ceiling(start + length), 0, size));

    /// <summary>
    /// How much of the pixel at (x, y) lies inside the rounded box, from 0 to 1 — by its centre's
    /// distance from the edge, which is a one-pixel smoothing of the edge and plenty for a light.
    /// </summary>
    private static double Coverage(int x, int y, TargetBox box, double radius)
    {
        if (box.Width <= 0 || box.Height <= 0)
            return 0;

        var r = Math.Clamp(radius, 0, Math.Min(box.Width, box.Height) / 2);
        var halfW = box.Width / 2;
        var halfH = box.Height / 2;
        var qx = Math.Abs(x + 0.5 - (box.X + halfW)) - (halfW - r);
        var qy = Math.Abs(y + 0.5 - (box.Y + halfH)) - (halfH - r);
        var outside = Math.Sqrt((Math.Max(qx, 0) * Math.Max(qx, 0)) + (Math.Max(qy, 0) * Math.Max(qy, 0)));
        var distance = outside + Math.Min(Math.Max(qx, qy), 0) - r;

        return Math.Clamp(0.5 - distance, 0, 1);
    }

    private static void Check(int width, int height, int[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        if (pixels.Length < width * height)
            throw new ArgumentException($"{width}×{height} pixels do not fit in {pixels.Length}.", nameof(pixels));
    }
}

namespace Cueline;

/// <summary>
/// A rectangle in pixels that may fall between them: worked out — scaled, centred, joined — before it
/// is drawn, such as a box in pixels of the finished film. A <see cref="PixelRect"/> is one already on
/// whole pixels.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">How wide it is.</param>
/// <param name="Height">How tall it is.</param>
internal readonly record struct Rect(double X, double Y, double Width, double Height)
{
    /// <summary>The smallest rectangle holding all of them.</summary>
    public static Rect Union(IReadOnlyList<Rect> boxes)
    {
        ArgumentNullException.ThrowIfNull(boxes);

        var left = boxes.Min(b => b.X);
        var top = boxes.Min(b => b.Y);

        return new Rect(left, top, boxes.Max(b => b.X + b.Width) - left, boxes.Max(b => b.Y + b.Height) - top);
    }
}

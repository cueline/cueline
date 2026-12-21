namespace Cueline;

/// <summary>
/// A rectangle of whole pixels: a box inside a picture, in that picture's own pixels (the element an
/// inset boxes), or a window on the screen, in physical pixels. What the pixels are is said where one
/// is held; the shape and the sums are the same.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">How wide it is.</param>
/// <param name="Height">How tall it is.</param>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    /// <summary>Whether the two share at least one pixel.</summary>
    internal bool Overlaps(PixelRect other)
        => Width > 0 && Height > 0 && other.Width > 0 && other.Height > 0
            && X < other.X + other.Width && other.X < X + Width
            && Y < other.Y + other.Height && other.Y < Y + Height;
}

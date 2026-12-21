namespace Cueline;

/// <summary>
/// Places a photographed inset on the page it was taken from: how many of its pixels make one pixel of
/// the page, and where the boxed element is in its own pixels. The same arithmetic for every engine.
/// </summary>
internal static class InsetFrame
{
    /// <summary>
    /// The picture with its <see cref="InsetPicture.Density"/> set and, when an element is marked, its
    /// <see cref="InsetPicture.Highlight"/> in the picture's own pixels.
    /// </summary>
    /// <param name="shot">The picture as it was taken.</param>
    /// <param name="left">Where the picture starts on the page, in page pixels.</param>
    /// <param name="top">Where the picture starts on the page, in page pixels.</param>
    /// <param name="width">How wide the picture is on the page, in page pixels.</param>
    /// <param name="marked">The element to box, in page pixels, or <c>null</c> for none.</param>
    public static InsetPicture Of(
        InsetPicture shot, double left, double top, double width, (double X, double Y, double Width, double Height)? marked)
    {
        ArgumentNullException.ThrowIfNull(shot);

        var scale = width > 0 ? shot.Width / width : 1;
        var picture = shot with { Density = scale };

        return marked is not { } box
            ? picture
            : picture with
            {
                Highlight = new PixelRect(
                    (int)Math.Round((box.X - left) * scale),
                    (int)Math.Round((box.Y - top) * scale),
                    (int)Math.Round(box.Width * scale),
                    (int)Math.Round(box.Height * scale)),
            };
    }
}

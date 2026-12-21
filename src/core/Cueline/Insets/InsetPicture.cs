namespace Cueline;

/// <summary>
/// A picture taken during a run for an inset: a PNG, its size, and optionally a box to draw on it.
/// </summary>
/// <param name="Png">The picture, as PNG bytes.</param>
/// <param name="Width">How wide it is, in its own pixels.</param>
/// <param name="Height">How tall.</param>
/// <param name="Highlight">
/// A box to draw on the picture, in its own pixels — the element the narration is talking about —
/// or <c>null</c> for none. Drawn when the film is cut, not on the page: a box drawn on the page would
/// be filmed too.
/// </param>
/// <param name="Density">
/// How many of the picture's pixels make one pixel of the page — 2 for a page shown at a device scale
/// factor of two. An inset is never shown larger than the page showed it, so a small element stays
/// crisp instead of being blown up.
/// </param>
public sealed record InsetPicture(byte[] Png, int Width, int Height, PixelRect? Highlight = null, double Density = 1)
{
    /// <summary>
    /// A PNG with its size read from the file itself, so nobody has to say it twice.
    /// </summary>
    public static InsetPicture FromPng(byte[] png, PixelRect? highlight = null, double density = 1)
    {
        ArgumentNullException.ThrowIfNull(png);

        // The size is in the first chunk, at a fixed place: eight bytes of signature, eight of chunk
        // header, then width and height as big-endian integers.
        if (png.Length < 24 || png[0] != 0x89 || png[1] != (byte)'P' || png[2] != (byte)'N' || png[3] != (byte)'G')
            throw new ArgumentException("An inset picture has to be a PNG.", nameof(png));

        var width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
        var height = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];

        return new InsetPicture(png, width, height, highlight, density > 0 ? density : 1);
    }
}

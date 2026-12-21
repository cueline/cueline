using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Cueline.Desktop;

/// <summary>
/// A picture of a rectangle of the screen, as the compositor shows it — layered windows included —
/// for the guide's stills, an inset photographed from a control, and the picture beside
/// <c>failure.json</c>.
/// <para>
/// GDI rather than ffmpeg: one picture needs no process, and it is taken at the very moment it is
/// asked for. <see cref="Native.CaptureBlt"/> is what puts Cueline's own layered windows in it — the
/// covers above all, so a covered control is covered in every picture as it is in the film.
/// </para>
/// </summary>
internal static class ScreenPicture
{
    /// <summary>A rectangle of the screen, in physical pixels, as PNG bytes.</summary>
    public static byte[] Png(int x, int y, int width, int height) => Encode(Take(x, y, width, height));

    /// <summary>A part of a picture already taken, in its own pixels, as PNG bytes.</summary>
    public static byte[] Png(BitmapSource picture, Mark crop)
        => Encode(new CroppedBitmap(picture, new Int32Rect(crop.X, crop.Y, crop.Width, crop.Height)));

    /// <summary>A whole picture already taken, as PNG bytes.</summary>
    public static byte[] Png(BitmapSource picture) => Encode(picture);

    /// <summary>A rectangle of the screen, in physical pixels.</summary>
    public static BitmapSource Take(int x, int y, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var screen = Native.GetDC(IntPtr.Zero);
        var memory = Native.CreateCompatibleDC(screen);
        var header = new Native.BitmapInfoHeader
        {
            Size = (uint)Marshal.SizeOf<Native.BitmapInfoHeader>(),
            Width = width,
            Height = -height, // top-down rows, as a BitmapSource holds them
            Planes = 1,
            BitCount = 32,
        };
        var bitmap = Native.CreateDIBSection(memory, ref header, 0, out var bits, IntPtr.Zero, 0);

        if (bitmap == IntPtr.Zero)
        {
            Native.DeleteDC(memory);
            _ = Native.ReleaseDC(IntPtr.Zero, screen);

            throw new CuelineException("The screen could not be photographed: Windows gave no memory for the picture.");
        }

        var previous = Native.SelectObject(memory, bitmap);

        try
        {
            if (!Native.BitBlt(memory, 0, 0, width, height, screen, x, y, Native.SourceCopy | Native.CaptureBlt))
                throw new CuelineException($"The screen could not be photographed (error {Marshal.GetLastWin32Error()}).");

            var stride = width * 4;
            var pixels = new byte[stride * height];

            Marshal.Copy(bits, pixels, 0, pixels.Length);

            // Bgr32, not Bgra32: what GDI leaves in the fourth byte is not an alpha, and a picture read
            // as transparent would be a blank one.
            var picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, stride);

            picture.Freeze();

            return picture;
        }
        finally
        {
            Native.SelectObject(memory, previous);
            Native.DeleteObject(bitmap);
            Native.DeleteDC(memory);

            // Nothing is left to do when a release fails on the way out.
            _ = Native.ReleaseDC(IntPtr.Zero, screen);
        }
    }

    private static byte[] Encode(BitmapSource picture)
    {
        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(picture));

        using var stream = new MemoryStream();

        encoder.Save(stream);

        return stream.ToArray();
    }
}

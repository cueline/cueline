using System.Buffers.Binary;

namespace Cueline.Render;

/// <summary>Reads what a PNG file says about itself without decoding it.</summary>
internal static class PngFile
{
    /// <summary>Eight bytes of signature, eight of chunk header, then width and height as big-endian integers.</summary>
    private const int HeaderLength = 24;

    /// <summary>The width and height a PNG says it has, or <c>null</c> for anything else or a file that cannot be read.</summary>
    public static (int Width, int Height)? Size(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            Span<byte> header = stackalloc byte[HeaderLength];

            if (file.Read(header) < HeaderLength || header[1] != (byte)'P' || header[2] != (byte)'N' || header[3] != (byte)'G')
                return null;

            return (BinaryPrimitives.ReadInt32BigEndian(header[16..20]), BinaryPrimitives.ReadInt32BigEndian(header[20..24]));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

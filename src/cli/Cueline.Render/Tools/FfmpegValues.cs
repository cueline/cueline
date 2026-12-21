using System.Globalization;

namespace Cueline.Render;

/// <summary>
/// Numbers as they are written into ffmpeg's arguments and filter graphs. Always with a dot: read with
/// a Polish or German locale, "2.5" would be written "2,5", which ffmpeg parses as two arguments and refuses.
/// </summary>
internal static class FfmpegValues
{
    /// <summary>A moment or a length in milliseconds, as seconds: <c>2500</c> is <c>2.5</c>.</summary>
    public static string Seconds(int ms) => (ms / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Seconds as whole milliseconds, rounded: <c>2.5</c> is <c>2500</c>.</summary>
    public static int Ms(double seconds) => (int)Math.Round(seconds * 1000);

    /// <summary>
    /// A still picture opened as an input lasting <paramref name="ms"/> — at <paramref name="fps"/> when
    /// given. Never without <c>-t</c>: a looped still is endless, and ffmpeg waits for an input to end.
    /// </summary>
    public static string[] Still(string path, int ms, int? fps = null)
        => fps is { } rate
            ? ["-loop", "1", "-framerate", Number(rate), "-t", Seconds(ms), "-i", path]
            : ["-loop", "1", "-t", Seconds(ms), "-i", path];

    /// <summary>A number with at most three decimals.</summary>
    public static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>A whole number.</summary>
    public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Bringing a picture to the film's size: fitted rather than stretched, with whatever is left over
    /// padded, so a picture of a different shape is letterboxed instead of distorted.
    /// </summary>
    public static string Fit(int width, int height)
        => $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2,setsar=1";

    /// <summary>A size an encoder takes: even, and at least two pixels — a mark half a pixel tall is nobody's intent.</summary>
    public static int Even(int value) => Math.Max(2, value - (value % 2));

    /// <summary>An offset or a size rounded down to even: encoders refuse odd dimensions.</summary>
    public static int EvenFloor(int value) => value - (value % 2);
}

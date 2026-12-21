using System.Diagnostics;
using System.Globalization;

using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// What the tests on real encoded video share: drawing a film with ffmpeg itself (lavfi), and reading
/// back one pixel, the loudness of a stretch or the length — as ffmpeg decodes them, not as the graph
/// reads. A machine without ffmpeg skips those tests instead of failing them.
/// </summary>
internal static class FfmpegFilm
{
    /// <summary>
    /// Draws <paramref name="source"/> (a lavfi graph) into <paramref name="name"/> in
    /// <paramref name="folder"/>: one picture when <paramref name="still"/>, sound only when
    /// <paramref name="audio"/>, a yuv420p video otherwise.
    /// </summary>
    public static async Task<string> DrawAsync(string folder, string name, string source, bool still = false, bool audio = false)
    {
        var path = Path.Combine(folder, name);

        await ExternalTool.RunAsync(
            "ffmpeg",
            still
                ? ["-v", "error", "-y", "-f", "lavfi", "-i", source, "-frames:v", "1", path]
                : audio
                    ? ["-v", "error", "-y", "-f", "lavfi", "-i", source, path]
                    : ["-v", "error", "-y", "-f", "lavfi", "-i", source, "-pix_fmt", "yuv420p", path],
            input: null,
            TestContext.Current.CancellationToken);

        return path;
    }

    /// <summary>One pixel of one frame, as ffmpeg decodes it.</summary>
    public static async Task<(int R, int G, int B)> PixelAsync(string film, int atMs, int x, int y)
    {
        var bytes = await ExternalTool.RunBytesAsync(
            "ffmpeg",
            [
                "-v", "error",
                "-ss", Seconds(atMs),
                "-i", film,
                "-frames:v", "1",
                "-vf", $"format=rgb24,crop=1:1:{x}:{y}",
                "-f", "rawvideo", "-pix_fmt", "rgb24", "-",
            ],
            TestContext.Current.CancellationToken);

        return (bytes[0], bytes[1], bytes[2]);
    }

    /// <summary>The root mean square of the film's sound between two moments, from 0 to 1.</summary>
    public static async Task<double> LoudnessAsync(string film, int fromMs, int toMs)
    {
        var pcm = await ExternalTool.RunBytesAsync(
            "ffmpeg",
            [
                "-v", "error",
                "-ss", Seconds(fromMs),
                "-t", Seconds(toMs - fromMs),
                "-i", film,
                "-vn", "-ac", "1", "-ar", "48000", "-f", "s16le", "-",
            ],
            TestContext.Current.CancellationToken);

        var sum = 0.0;
        var count = pcm.Length / 2;

        for (var i = 0; i < count; i++)
        {
            var sample = BitConverter.ToInt16(pcm, i * 2) / 32768.0;
            sum += sample * sample;
        }

        return count == 0 ? 0 : Math.Sqrt(sum / count);
    }

    /// <summary>How long the film is, as the cutter measures it.</summary>
    public static async Task<int> DurationMsAsync(string film)
        => await new FilmProbe().MeasureAsync(film, TestContext.Current.CancellationToken);

    /// <summary>Skips the test where ffmpeg is not installed: there is no film to test against.</summary>
    public static async Task RequireAsync()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("ffmpeg", "-version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });

            if (process is not null)
            {
                await process.StandardOutput.ReadToEndAsync();
                await process.WaitForExitAsync();

                if (process.ExitCode == 0)
                    return;
            }
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }

        Assert.Skip("ffmpeg is not installed, so there is no film to test against.");
    }

    private static string Seconds(int ms) => (ms / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
}

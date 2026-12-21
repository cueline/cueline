namespace Cueline.Render;

/// <summary>
/// A stretch of a finished film read back as small raw pictures, one frame at a time, for the checks
/// that look at what the viewer sees.
/// </summary>
/// <param name="command">ffmpeg.</param>
/// <param name="film">The finished film.</param>
/// <param name="columns">How wide each picture is scaled to.</param>
/// <param name="rows">How tall each picture is scaled to.</param>
/// <param name="colour">RGB, three bytes a pixel; grey, one byte a pixel, otherwise.</param>
internal sealed class FilmFrames(string command, string film, int columns, int rows, bool colour)
{
    /// <summary>The bytes of one picture.</summary>
    public int FrameSize => columns * rows * (colour ? 3 : 1);

    /// <summary>
    /// Hands every picture between <paramref name="fromMs"/> and <paramref name="toMs"/> to
    /// <paramref name="frame"/>, and refuses a stretch that came back with less than half the frames it
    /// should have: a seek past the end hands back nothing, and a check that cannot see has not passed.
    /// <paramref name="purpose"/> ends the error's sentence: "to check that it runs smoothly".
    /// </summary>
    public async Task<int> ReadAsync(
        int fromMs, int toMs, int fps, string purpose, Action<ReadOnlyMemory<byte>> frame, CancellationToken cancellationToken)
    {
        var read = await ExternalTool.RunFramesAsync(
            command,
            [
                "-v", "error",
                "-ss", FfmpegValues.Seconds(fromMs),
                "-t", FfmpegValues.Seconds(toMs - fromMs),
                "-i", film,
                "-an", "-sn",
                "-vf", $"scale={columns}:{rows}:flags=area,format={(colour ? "rgb24" : "gray")}",
                "-f", "rawvideo",
                "-",
            ],
            FrameSize,
            frame,
            cancellationToken);

        var expected = (int)((long)(toMs - fromMs) * fps / 1000);

        return read * 2 < expected
            ? throw new RenderException(
                $"Could not read the film '{film}' between {fromMs} and {toMs} ms {purpose}: " +
                $"{read} frame(s) came back where {expected} were expected.")
            : read;
    }
}

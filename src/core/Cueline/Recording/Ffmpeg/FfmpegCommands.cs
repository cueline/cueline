namespace Cueline;

/// <summary>The ffmpeg and ffprobe Cueline runs unless it is told another: the ones on the PATH.</summary>
internal static class FfmpegCommands
{
    /// <summary>ffmpeg: records, cuts and encodes.</summary>
    public const string Ffmpeg = "ffmpeg";

    /// <summary>ffprobe, which comes with ffmpeg: measures films and sounds.</summary>
    public const string Ffprobe = "ffprobe";
}

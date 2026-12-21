using System.ComponentModel;
using System.Diagnostics;

namespace Cueline;

/// <summary>
/// Starting the ffmpeg a take is recorded with, the same way for every engine: its input and error
/// streams redirected, no window, and the same advice when it cannot be started.
/// </summary>
internal static class FfmpegProcess
{
    /// <summary>
    /// The output every recording is written with: lossless and fast to encode, because it is raw
    /// material — the cut re-encodes it once, at the project's own settings.
    /// </summary>
    public static IReadOnlyList<string> LosslessOutput { get; } =
        ["-c:v", "libx264", "-preset", "ultrafast", "-crf", "0", "-pix_fmt", "yuv444p"];

    /// <summary>Starts ffmpeg with these arguments, its input and error streams redirected.</summary>
    /// <param name="ffmpegPath">The ffmpeg to start.</param>
    /// <param name="arguments">What it is told.</param>
    /// <param name="who">What is being recorded, for the message when it cannot start ("a desktop").</param>
    /// <exception cref="CuelineException">ffmpeg could not be started — missing, most often.</exception>
    public static Process Start(string ffmpegPath, IEnumerable<string> arguments, string who)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        var start = ProgramStart.For(ffmpegPath, arguments);

        start.RedirectStandardInput = true;
        start.RedirectStandardError = true;
        start.CreateNoWindow = true;

        // A missing ffmpeg is a Win32Exception from Process.Start, not a null: both get the same advice.
        return ProgramStart.Start(
            start,
            ex =>
            {
                var message = $"'{ffmpegPath}' could not be started. Recording {who} needs ffmpeg — see 'cueline doctor'.";

                return ex is null ? new CuelineException(message) : new CuelineException(message, ex);
            },
            static ex => ex is Win32Exception or InvalidOperationException);
    }
}

using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Cueline.Desktop;

/// <summary>
/// One take's recording: ffmpeg filming a rectangle of the screen, real pointer included.
/// <para>
/// Lossless and fast to encode, because this is the raw material and not the film: the renderer
/// re-encodes everything once, at the project's own settings. Matroska because a file stopped
/// abruptly — a test that crashed — is still readable up to where it stopped.
/// </para>
/// </summary>
internal sealed class Recorder : IAsyncDisposable
{
    /// <summary>How many of ffmpeg's last error lines a failed recording quotes.</summary>
    private const int ErrorLinesKept = 10;

    /// <summary>How long ffmpeg may take to finish the file once it is asked to stop, before it is killed.</summary>
    private static readonly TimeSpan FinishTimeout = TimeSpan.FromSeconds(15);

    /// <summary>How long a killed ffmpeg is waited for.</summary>
    private const int KilledWaitMs = 5000;

    private readonly Process _process;
    private readonly FfmpegErrorTail _errors = new(ErrorLinesKept);
    private volatile bool _aborted;
    private bool _disposed;

    private Recorder(Process process, string path)
    {
        _process = process;
        Path = path;
    }

    /// <summary>The file being written.</summary>
    public string Path { get; }

    /// <summary>
    /// Starts recording this rectangle of the screen, in physical pixels, <paramref name="fps"/> frames a
    /// second — the film's own rate, so the cut has nothing to repeat or drop.
    /// </summary>
    public static Recorder Start(string ffmpeg, string directory, string name, int x, int y, int width, int height, int fps)
    {
        Directory.CreateDirectory(directory);

        var path = System.IO.Path.Combine(directory, name);
        var process = FfmpegProcess.Start(
            ffmpeg,
            [
                "-y", "-loglevel", "error",
                "-f", "gdigrab", "-framerate", fps.ToString(CultureInfo.InvariantCulture), "-draw_mouse", "1",
                "-offset_x", x.ToString(CultureInfo.InvariantCulture),
                "-offset_y", y.ToString(CultureInfo.InvariantCulture),
                "-video_size", string.Create(CultureInfo.InvariantCulture, $"{width}x{height}"),
                "-i", "desktop",
                .. FfmpegProcess.LosslessOutput,
                path,
            ],
            "a desktop");

        var recorder = new Recorder(process, path);

        // The last lines are kept to say why a recording failed; a blank one says nothing.
        process.ErrorDataReceived += (_, line) =>
        {
            if (!string.IsNullOrWhiteSpace(line.Data))
                recorder._errors.Add(line.Data);
        };
        process.BeginErrorReadLine();

        return recorder;
    }

    /// <summary>
    /// Stops recording at once, and throws the recording away when it is disposed: something that must
    /// not be in any film was filmed. Safe to call from any thread, and more than once.
    /// </summary>
    public void Abort()
    {
        _aborted = true;
        Abandon();
    }

    /// <summary>Kills ffmpeg and waits a little for it to go; one that is already gone is fine.</summary>
    private void Abandon()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill();
                _process.WaitForExit(KilledWaitMs);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Already gone.
        }
    }

    /// <summary>
    /// Stops recording the way ffmpeg likes to be stopped, so the file is finished properly.
    /// <para>
    /// A recording ffmpeg did not finish — it failed on its own, or had to be killed because it would
    /// not stop — throws a <see cref="CuelineException"/> with ffmpeg's last words: a broken file must
    /// not be cut into a film that looks fine. An aborted recording is thrown away and does not throw.
    /// </para>
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        var killed = false;

        if (!_process.HasExited)
        {
            try
            {
                await _process.StandardInput.WriteAsync('q');
                await _process.StandardInput.FlushAsync();
            }
            catch (IOException)
            {
                // Already on its way out.
            }

            using var patience = new CancellationTokenSource(FinishTimeout);

            try
            {
                await _process.WaitForExitAsync(patience.Token);
            }
            catch (OperationCanceledException)
            {
                killed = true;
                Abandon();
            }
        }

        // Both error streams are read to the end before the exit code and the last lines are used.
        int? exitCode = null;

        try
        {
            if (_process.HasExited)
            {
                _process.WaitForExit();
                exitCode = _process.ExitCode;
            }
        }
        catch (InvalidOperationException)
        {
            // No exit code to read: the process could not be waited for, which says nothing on its own.
        }

        _process.Dispose();

        if (_aborted)
        {
            DesktopSession.TryDelete(Path);
            return;
        }

        if (killed || exitCode is not (null or 0))
        {
            var said = _errors.IsEmpty ? string.Empty : $" ffmpeg said: {_errors.Join(" | ")}";

            var how = killed ? "did not stop within 15 seconds and was killed" : $"exited with code {exitCode}";

            throw new CuelineException($"The desktop recording '{Path}' failed: ffmpeg {how}.{said}");
        }
    }
}

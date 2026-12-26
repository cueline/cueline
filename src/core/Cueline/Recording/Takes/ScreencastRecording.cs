using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Threading.Channels;

namespace Cueline;

/// <summary>
/// One take's recording of a Chromium page from its DevTools screencast: the page's own frames, as
/// the browser paints them, written losslessly into a video by ffmpeg.
/// <para>
/// <b>Shared by both browser packages.</b> Selenium reaches DevTools through its own session and
/// Playwright through a CDP session; everything after the wire — the frames, the clock they are laid
/// on, ffmpeg and its failures — is the same, so it lives here once and a film of one story looks the
/// same whichever library drove the browser. The caller hands in how to send a command, which of its
/// library's exceptions mean the browser is going away, and how to hear frames.
/// </para>
/// <para>
/// <b>Why not the library's own recorder.</b> Playwright's encodes VP8 at a low fixed bitrate: the
/// dark gradients of boards come out in bands and blocks, baked into the film before the cut ever
/// sees them. Here the frames are asked for at full quality, at the page's own size, and written with
/// libx264 at crf 0 in 4:4:4 — raw material, re-encoded once by the cut at the project's settings.
/// Matroska, so a test that dies mid-take leaves a readable file.
/// </para>
/// <para>
/// The browser sends a frame only when something on the page is painted again. Two things follow.
/// Frames are written at a constant rate — the film's own, <c>"encoding.fps"</c> — the last one
/// repeated until the next arrives, so the file's clock is the page's clock (<see cref="FrameClock"/>). And a page that changes only on the compositor — a cursor
/// travelling by transform — paints nothing at all in headless Chrome, so while recording a one-pixel
/// mark in a corner changes its alpha on every animation frame (<see cref="Ticker"/>): enough for the
/// browser to paint, far too little for anyone to see.
/// </para>
/// <para>
/// Frames are handed from the DevTools thread to a writer of their own, so a slow ffmpeg never holds
/// up the replies to other DevTools commands; and a recording ffmpeg could not finish is a failure of
/// the run, with ffmpeg's own words, not a broken file found at the cut.
/// </para>
/// </summary>
internal sealed class ScreencastRecording : IAsyncDisposable
{
    /// <summary>
    /// Frames per second written to the file when nobody says otherwise: the default of
    /// <c>"encoding.fps"</c>. A take recorded at the film's own rate reaches the cut with nothing to
    /// repeat or drop.
    /// </summary>
    public const int DefaultFps = 30;

    /// <summary>
    /// The JPEG quality frames are asked for at. The top of the scale: anything less is the banding
    /// this recorder exists to avoid, and the file it goes into is lossless.
    /// </summary>
    public const int Quality = 100;

    /// <summary>
    /// Keeps the page painting while it is recorded. A 1×1 mark at the bottom-right corner, its alpha
    /// switching between 1% and 2% black on every animation frame: the browser paints, the eye sees
    /// nothing. Pointer events pass through it.
    /// </summary>
    public const string Ticker = """
        (function () {
            if (window.__cuelineTicker) return;
            window.__cuelineTicker = true;
            function start() {
                const dot = document.createElement('div');
                dot.id = 'cueline-ticker';
                dot.style.cssText = 'position:fixed;right:0;bottom:0;width:1px;height:1px;pointer-events:none;z-index:2147483646;';
                (document.body || document.documentElement).appendChild(dot);
                let odd = false;
                (function frame() {
                    if (!dot.isConnected) (document.body || document.documentElement).appendChild(dot);
                    odd = !odd;
                    dot.style.background = odd ? 'rgba(0,0,0,0.01)' : 'rgba(0,0,0,0.02)';
                    requestAnimationFrame(frame);
                })();
            }
            if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
        })();
        """;

    /// <summary>How many of ffmpeg's last lines are kept to explain a failure.</summary>
    private const int ErrorLines = 20;

    /// <summary>How long ffmpeg may take to finish the file once its input is closed, before it is killed.</summary>
    private static readonly TimeSpan FinishTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How long <c>ffmpeg -version</c> may take before the ffmpeg is taken for one that cannot start.</summary>
    private static readonly TimeSpan VersionTimeout = TimeSpan.FromSeconds(5);

    private readonly Func<string, IReadOnlyDictionary<string, object>, Task> _send;
    private readonly Func<Exception, bool> _closing;
    private readonly Process _ffmpeg;
    private readonly Stream _input;
    private readonly Channel<(string Data, double At)> _frames = Channel.CreateUnbounded<(string, double)>(new() { SingleReader = true });
    private readonly FfmpegErrorTail _errors = new(ErrorLines);
    private readonly Task _writer;
    private readonly FrameClock _clock;

    private Action _detach = () => { };
    private volatile bool _stopped;
    private int _disposed;
    private byte[]? _last;
    private IOException? _broken;

    private ScreencastRecording(
        Func<string, IReadOnlyDictionary<string, object>, Task> send, Func<Exception, bool> closing, Process ffmpeg, string path, int fps)
    {
        _send = send;
        _closing = closing;
        _ffmpeg = ffmpeg;
        _clock = new FrameClock(fps);
        _input = ffmpeg.StandardInput.BaseStream;
        Path = path;
        _writer = Task.Run(WriteAsync);
    }

    /// <summary>The file being written.</summary>
    public string Path { get; }

    /// <summary>
    /// How well the browser kept up: frames sent, dropped and repeated, and the longest wait. Final
    /// once the recording is disposed.
    /// </summary>
    public RecordedFrames Frames => _clock.Summary();

    /// <summary>
    /// What <c>Page.startScreencast</c> is asked: frames at full quality and no larger than the page,
    /// which is the size of the picture — a frame scaled down by the browser is text gone soft.
    /// </summary>
    internal static IReadOnlyDictionary<string, object> StartParameters(int width, int height) => new Dictionary<string, object>
    {
        ["format"] = "jpeg",
        ["quality"] = Quality,
        ["maxWidth"] = width,
        ["maxHeight"] = height,
    };

    /// <summary>
    /// What ffmpeg is told: JPEG frames on its input at <paramref name="fps"/>, the picture at exactly
    /// <paramref name="width"/> by <paramref name="height"/>, written lossless and quick.
    /// </summary>
    internal static IReadOnlyList<string> Arguments(string path, int width, int height, int fps)
    {
        var size = string.Create(CultureInfo.InvariantCulture, $"{width}:{height}");

        return
        [
            "-y", "-loglevel", "error",
            "-f", "image2pipe", "-c:v", "mjpeg", "-framerate", fps.ToString(CultureInfo.InvariantCulture), "-i", "-",
            "-vf", $"scale={size}:flags=bicubic,setsar=1",
            .. FfmpegProcess.LosslessOutput,
            path,
        ];
    }

    /// <summary>Whether <paramref name="ffmpegPath"/> can be started at all.</summary>
    public static bool CanStart(string ffmpegPath) => CanStart(ffmpegPath, VersionTimeout);

    /// <summary>
    /// Whether <paramref name="ffmpegPath"/> can be started at all, given <paramref name="patience"/> to
    /// answer. Both of its outputs are read, so a program that says a lot on either cannot block on a
    /// full pipe; one that does not answer in time is killed and counts as one that cannot start.
    /// </summary>
    internal static bool CanStart(string ffmpegPath, TimeSpan patience)
    {
        try
        {
            var start = ProgramStart.For(ffmpegPath, ["-hide_banner", "-version"]);

            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            start.CreateNoWindow = true;

            ProgramStart.Resolve(start);

            using var process = Process.Start(start);

            if (process is null)
                return false;

            var drained = Task.WhenAll(process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());

            if (!process.WaitForExit(patience))
            {
                Kill(process);

                return false;
            }

            drained.Wait(patience);

            return process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// Starts recording the page into <paramref name="directory"/>, at <paramref name="width"/> by
    /// <paramref name="height"/>.
    /// </summary>
    /// <param name="send">Sends one DevTools command with its parameters.</param>
    /// <param name="closing">Whether an exception from <paramref name="send"/> only means the browser is on its way out.</param>
    /// <param name="attach">
    /// Starts handing <c>Page.screencastFrame</c> events to <see cref="Frame(string, double, int)"/> and returns what stops it.
    /// </param>
    /// <param name="ffmpegPath">The ffmpeg to write with.</param>
    /// <param name="directory">Where the file goes.</param>
    /// <param name="name">The file's name.</param>
    /// <param name="width">The picture's width, which is the page's.</param>
    /// <param name="height">The picture's height, which is the page's.</param>
    /// <param name="fps">Frames a second written to the file: the film's own, <c>"encoding.fps"</c>.</param>
    /// <param name="who">What is being recorded, for the message when ffmpeg cannot start ("a Selenium story").</param>
    public static async Task<ScreencastRecording> StartAsync(
        Func<string, IReadOnlyDictionary<string, object>, Task> send,
        Func<Exception, bool> closing,
        Func<ScreencastRecording, Action> attach,
        string ffmpegPath,
        string directory,
        string name,
        int width,
        int height,
        int fps,
        string who)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fps);

        Directory.CreateDirectory(directory);

        var path = System.IO.Path.Combine(directory, name);
        var process = FfmpegProcess.Start(ffmpegPath, Arguments(path, width, height, fps), who);

        var recording = new ScreencastRecording(send, closing, process, path, fps);

        try
        {
            process.ErrorDataReceived += (_, e) => recording._errors.Add(e.Data);
            process.BeginErrorReadLine();

            recording._detach = attach(recording);

            await send("Page.startScreencast", StartParameters(width, height));
        }
        catch
        {
            // Nothing will ever be written: let ffmpeg go and the file with it.
            recording._detach();
            recording._frames.Writer.TryComplete();
            Kill(process);
            process.Dispose();
            throw;
        }

        return recording;
    }

    /// <summary>
    /// One <c>Page.screencastFrame</c>: its base64 JPEG, its timestamp in seconds and the number the
    /// browser wants acknowledged. Safe to call from the DevTools thread.
    /// </summary>
    public void Frame(JsonElement frame)
        => Frame(
            frame.GetProperty("data").GetString() ?? string.Empty,
            frame.GetProperty("metadata").GetProperty("timestamp").GetDouble(),
            frame.GetProperty("sessionId").GetInt32());

    /// <inheritdoc cref="Frame(JsonElement)"/>
    /// <param name="data">The frame's base64 JPEG.</param>
    /// <param name="timestamp">When the browser painted it, in seconds.</param>
    /// <param name="sessionId">The number the browser wants acknowledged.</param>
    public void Frame(string data, double timestamp, int sessionId)
    {
        if (_stopped)
            return;

        _frames.Writer.TryWrite((data, timestamp));

        // Acknowledged off this thread: the browser sends the next frame only once this one is.
        _ = AcknowledgeAsync(sessionId);
    }

    /// <summary>
    /// Stops the screencast and finishes the file, holding the last picture until the moment this was
    /// called, so the file is as long as the take was.
    /// </summary>
    /// <exception cref="CuelineException">ffmpeg could not write the recording.</exception>
    public async ValueTask DisposeAsync()
    {
        // Once only, even when two callers race: a second finish would close ffmpeg's input twice and
        // dispose the process under the first.
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        var end = Now();

        _stopped = true;
        _detach();

        // A browser that refuses to stop, or a frame that cannot be written, still gets its file
        // finished and ffmpeg let go first: thrown straight away, it would leave ffmpeg running.
        var refused = await StopScreencastAsync();
        var unwritten = await DrainAsync();

        HoldLastPictureUntil(end);

        var exited = await FinishFfmpegAsync();

        (refused ?? unwritten)?.Throw();
        ThrowIfBroken(exited);
    }

    /// <summary>Asks the browser to stop sending frames; what it refused with, for after ffmpeg is done.</summary>
    private async Task<ExceptionDispatchInfo?> StopScreencastAsync()
    {
        try
        {
            await _send("Page.stopScreencast", new Dictionary<string, object>());
        }
        catch (Exception ex) when (_closing(ex))
        {
            // The browser is already on its way out; what was sent is written.
        }
#pragma warning disable CA1031 // Do not catch general exception types: rethrown once ffmpeg is done.
        catch (Exception ex)
        {
            return ExceptionDispatchInfo.Capture(ex);
        }
#pragma warning restore CA1031

        return null;
    }

    /// <summary>Writes the frames still queued; a frame that could not be written, for after ffmpeg is done.</summary>
    private async Task<ExceptionDispatchInfo?> DrainAsync()
    {
        _frames.Writer.TryComplete();

        try
        {
            await _writer;
        }
#pragma warning disable CA1031 // Do not catch general exception types: rethrown once ffmpeg is done.
        catch (Exception ex)
        {
            // Bad data from the browser: ffmpeg still goes.
            return ExceptionDispatchInfo.Capture(ex);
        }
#pragma warning restore CA1031

        return null;
    }

    /// <summary>
    /// Repeats the last picture until <paramref name="end"/>. A browser's frame clock is wall-clock
    /// seconds; held only when it plainly agrees, so a browser that counts from elsewhere never gets an
    /// hour of its last picture.
    /// </summary>
    private void HoldLastPictureUntil(double end)
    {
        if (_last is null)
            return;

        for (var hold = _clock.HoldUntil(end); hold > 0 && _broken is null; hold--)
            Put(_last);
    }

    /// <summary>Closes ffmpeg's input and waits for it to finish the file; its exit code, -1 when it had to be killed.</summary>
    private async Task<int> FinishFfmpegAsync()
    {
        try
        {
            _input.Close();
        }
        catch (IOException)
        {
            // ffmpeg already closed its end; whether the file is whole is told by its exit code below.
        }

        using var patience = new CancellationTokenSource(FinishTimeout);

        try
        {
            await _ffmpeg.WaitForExitAsync(patience.Token);
        }
        catch (OperationCanceledException)
        {
            Kill(_ffmpeg);
        }

        var exited = _ffmpeg.HasExited ? _ffmpeg.ExitCode : -1;

        _ffmpeg.Dispose();

        return exited;
    }

    /// <exception cref="CuelineException">ffmpeg did not write the whole recording.</exception>
    private void ThrowIfBroken(int exited)
    {
        if (exited == 0 && _broken is null)
            return;

        var said = _errors.Join(Environment.NewLine);

        throw new CuelineException(
            $"ffmpeg could not write the recording '{Path}' (exit code {exited}). Its last words:" +
            Environment.NewLine + (said.Length > 0 ? said : _broken?.Message ?? "(nothing)"));
    }

    private async Task AcknowledgeAsync(int number)
    {
        try
        {
            await _send("Page.screencastFrameAck", new Dictionary<string, object> { ["sessionId"] = number });
        }
        catch (Exception ex) when (_closing(ex) || ex is ObjectDisposedException)
        {
            // The take is closing; the frames after this one are not wanted.
        }
    }

    /// <summary>
    /// Writes each frame at its place on the film's clock, which starts with the first frame — the last
    /// one repeated over any gap, so a still page is a still stretch of film and not a missing one. See
    /// <see cref="FrameClock"/>.
    /// </summary>
    private async Task WriteAsync()
    {
        await foreach (var (data, at) in _frames.Reader.ReadAllAsync())
        {
            if (_broken is not null)
                continue;

            var jpeg = Convert.FromBase64String(data);
            var (repeat, write) = _clock.Arrive(at);

            if (_last is not null)
            {
                for (; repeat > 0 && _broken is null; repeat--)
                    Put(_last);
            }

            if (write)
                Put(jpeg);

            _last = jpeg;
        }
    }

    private void Put(byte[] jpeg)
    {
        try
        {
            _input.Write(jpeg);
        }
        catch (IOException ex)
        {
            _broken = ex;
        }
    }

    private static double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill();
        }
        catch (InvalidOperationException)
        {
            // Gone between the question and the kill.
        }
    }
}

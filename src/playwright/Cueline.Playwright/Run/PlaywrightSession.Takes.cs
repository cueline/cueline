using System.Text.Json;

using Cueline.Artifacts;

using Microsoft.Playwright;

namespace Cueline.Playwright;

public partial class PlaywrightSession
{
    /// <summary>
    /// Holds the clapperboard up and notes when it came down. See <see cref="SlateCard"/>.
    /// <para>
    /// Tied to there being a camera rather than to there being an audience: it exists to tie the
    /// run's clock to a video file, which is a fact about recording and not about how the film
    /// looks. A run with no camera waits for nothing and has nothing injected.
    /// </para>
    /// </summary>
    private async Task ClapAsync(CancellationToken cancellationToken)
    {
        if (_options.VideoDirectory is null)
            return;

        _log.SlateEndedAtMs = await PlaywrightSlate.ClapAsync(
            Page,
            _options.SlateHold,
            () => _log.NowMs,
            cancellationToken);
    }

    /// <summary>
    /// Whether this run is recorded from Chromium's screencast, losslessly, rather than by Playwright's
    /// own recorder. Whenever there is a camera and ffmpeg to write with — the session always launches
    /// Chromium. Without ffmpeg the run still records, through Playwright, and says what it is missing.
    /// </summary>
    private static bool Lossless(PlaywrightOptions options)
    {
        if (options.VideoDirectory is null)
            return false;

        if (ScreencastRecording.CanStart(options.Ffmpeg))
            return true;

        Console.Error.WriteLine(
            $"cueline: '{options.Ffmpeg}' could not be started, so this take is recorded by Playwright's own " +
            "recorder (VP8 at a low bitrate: dark gradients band). Install ffmpeg for a lossless recording — see 'cueline doctor'.");

        return false;
    }

    private static Task<IBrowserContext> OpenAsync(IBrowser browser, PlaywrightOptions options, bool lossless)
    {
        var size = new ViewportSize { Width = options.Width ?? CaptureEntry.DefaultWidth, Height = options.Height ?? CaptureEntry.DefaultHeight };
        var playwrightRecords = options.VideoDirectory is not null && !lossless;

        return browser.NewContextAsync(new()
        {
            ViewportSize = size,
            Locale = options.Locale,

            // One page pixel to one picture pixel: the screencast is asked for frames the size of the
            // page, and a scale factor above one would only have the browser shrink them again.
            DeviceScaleFactor = lossless ? 1 : null,

            RecordVideoDir = playwrightRecords ? options.VideoDirectory : null,

            // Recording captures the viewport, so these have to agree. Left to differ, Playwright
            // scales the picture and text goes soft in a way that only shows up in the finished
            // film.
            RecordVideoSize = playwrightRecords
                ? new RecordVideoSize { Width = size.Width, Height = size.Height }
                : null,
        });
    }

    /// <summary>
    /// Starts the lossless camera on this take's page — after it has opened its address, as Selenium
    /// does, and before the clapperboard, which is what ties the file's clock to the run's.
    /// </summary>
    private async Task RollAsync()
    {
        if (!_lossless)
            return;

        var page = Page;
        var size = page.ViewportSize ?? new PageViewportSizeResult { Width = _options.Width ?? CaptureEntry.DefaultWidth, Height = _options.Height ?? CaptureEntry.DefaultHeight };

        // The init script reaches the next document; the one in front of us gets it now.
        await page.EvaluateAsync(ScreencastRecording.Ticker);

        var cdp = await _context.NewCDPSessionAsync(page);

        _screencast = await ScreencastRecording.StartAsync(
            (method, parameters) => cdp.SendAsync(method, new Dictionary<string, object>(parameters)),
            ex => ex is PlaywrightException or InvalidOperationException,
            recording =>
            {
                void OnFrame(object? sender, JsonElement? frame)
                {
                    if (frame is { } e)
                        recording.Frame(e);
                }

                var frames = cdp.Event("Page.screencastFrame");

                frames.OnEvent += OnFrame;

                return () => frames.OnEvent -= OnFrame;
            },
            _options.Ffmpeg,
            _options.VideoDirectory!,
            TakeFiles.Unique(_log.Takes.Count),
            size.Width,
            size.Height,
            _options.Fps ?? ScreencastRecording.DefaultFps,
            "a Playwright story");
    }

    private async Task CloseTakeAsync()
    {
        var video = Page.Video;
        var recording = _screencast;

        _screencast = null;

        try
        {
            try
            {
                await _stage.PauseRedactionAsync();
            }
            finally
            {
                // Finished while the page is still there to be told to stop, and held to this moment.
                if (recording is not null)
                    await recording.DisposeAsync();
            }
        }
        finally
        {
            await _context.CloseAsync();
        }

        _log.Close(recording?.Path ?? (video is null ? null : await video.PathAsync()), _log.NowMs, frames: recording?.Frames);
    }
}

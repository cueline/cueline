using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Artifacts;

using OpenQA.Selenium;
using OpenQA.Selenium.DevTools;

namespace Cueline.Selenium;

/// <summary>
/// A browser Selenium drives, opened and ready, with the camera already running when there is one.
/// <para>
/// Kept to the same order as <c>PlaywrightSession</c>: the
/// page sized to the picture, the application told it is filmed, the address opened, the clapperboard
/// held up, the story played, and the takes written down when it closes — so the timeline it leaves is
/// written by the very same code (<c>RunFiles</c>, <c>TimelineFile</c>) and cut by the very same renderer.
/// </para>
/// </summary>
public sealed class SeleniumSession : IStorySession<ISeleniumStage>
{
    private readonly SeleniumOptions _options;
    private readonly SeleniumStage _stage;
    private readonly TakeLog _log = new();

    private IWebDriver _driver;
    private DevToolsSession? _devTools;
    private ScreencastRecording? _screencast;

    private SeleniumSession(SeleniumOptions options, IWebDriver driver, SeleniumStage stage)
    {
        _options = options;
        _driver = driver;
        _stage = stage;
    }

    /// <summary>Opens a browser and, when asked for, starts recording it.</summary>
    public static async Task<SeleniumSession> StartAsync(SeleniumOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        var driver = Open(options);
        var stage = new SeleniumStage(
            driver, options.Tempo, options.ShowCursor, options.Highlight ?? Highlights.Default, options.Scroll ?? Scrolls.Default, options.Click, options.Outline);
        var session = new SeleniumSession(options, driver, stage);

        try
        {
            await session.PrepareAsync(cancellationToken);
        }
        catch
        {
            await session.DisposeAsync();
            throw;
        }

        return session;
    }

    /// <summary>The driver this session is on. Changes when a new take is opened.</summary>
    public IWebDriver Driver => _driver;

    /// <summary>Where stories are played and what page objects are given.</summary>
    public ISeleniumStage Stage => _stage;

    bool IStorySession<ISeleniumStage>.Filmed => VideoPath is not null;

    /// <summary>The page when a step failed, with what the failed step drew last covered too.</summary>
    async Task<bool> IStorySession<ISeleniumStage>.PhotographAsync(string path)
    {
        await _stage.RefreshRedactionAsync();

        ((ITakesScreenshot)_driver).GetScreenshot().SaveAsFile(path);

        return true;
    }

    /// <summary>When the session began. Every time the run writes down is measured from here.</summary>
    public DateTimeOffset RecordingStartedAt => _log.StartedAt;

    /// <summary>Every take, in order, once the session has been closed.</summary>
    public IReadOnlyList<Take> Takes => _log.Takes;

    /// <summary>
    /// How many places were covered over the whole run, or <c>null</c> when nothing was asked to be.
    /// See <see cref="Redaction"/>.
    /// </summary>
    public int? RedactedPlaces => _stage.RedactedPlaces;

    IReadOnlyList<Artifacts.UnreadSelector> IStorySession<ISeleniumStage>.UnreadSelectors => _stage.UnreadSelectors;

    IReadOnlyList<string> IStorySession<ISeleniumStage>.RedactionWarnings => _stage.RedactionWarnings;

    /// <summary>Where the last video ended up, or <c>null</c> when nothing was recorded.</summary>
    public string? VideoPath => _log.LastVideo;

    /// <summary>
    /// Starts a new take: closes this browser and opens a fresh one — no cookies, no storage, no sign-in.
    /// Call it from inside <see cref="Step.OffCamera(Func{Task})"/>: it happens between two video files,
    /// so it is off the film by definition.
    /// </summary>
    public async Task NewTakeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await CloseTakeAsync();

        _driver = Open(_options);
        _log.Begin();
        _stage.MoveTo(_driver);

        await PrepareAsync(cancellationToken);
    }

    /// <summary>Plays a story, with the timeline measured from the moment the session began.</summary>
    public Task<Timeline> PlayAsync(IEnumerable<Step> story, PlayOptions? options = null, CancellationToken cancellationToken = default)
        => _stage.PlayAsync(story, _log.Stamped(options), cancellationToken: cancellationToken);

    /// <summary>
    /// Photographs a step for the written guide — the whole page, and on Chromium the control the step
    /// touched on its own. What <see cref="PlayOptions.TakeStill"/> is on a frames-only run.
    /// </summary>
    public Task<StepStill> TakeStillAsync(int step, IReadOnlyList<Mark> marks, CancellationToken cancellationToken = default)
        => StepStills.TakeAsync(
            _options.FramesFolder,
            nameof(SeleniumOptions),
            step,
            marks,
            _devTools is null ? null : (_options.Width ?? CaptureEntry.DefaultWidth, _options.Height ?? CaptureEntry.DefaultHeight),
            path =>
            {
                ((ITakesScreenshot)_driver).GetScreenshot().SaveAsFile(path);
                return Task.CompletedTask;
            },
            async (path, crop) =>
            {
                if (await PageClip.ShootAsync(_devTools!, crop.X, crop.Y, crop.Width, crop.Height) is not { } png)
                    return false;

                await File.WriteAllBytesAsync(path, png, cancellationToken);

                return true;
            });

    /// <summary>
    /// Closes everything, in the order that produces whole video files: the recording first, then the
    /// browser.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        // Once only: a second close would quit a driver that is gone.
        if (Interlocked.Exchange(ref _closed, 1) != 0)
            return;

        await CloseTakeAsync();
    }

    private int _closed;

    private static IWebDriver Open(SeleniumOptions options)
        => (options.Driver ?? SeleniumOptions.Chrome)(options);

    /// <summary>
    /// Everything a take does before its first step: the page sized to the picture, the filming notice
    /// and the drawing scripts put into every document it will load, the address opened, the camera
    /// started and the clapperboard held up.
    /// </summary>
    private async Task PrepareAsync(CancellationToken cancellationToken)
    {
        var filmed = _options.VideoDirectory is not null;
        var width = _options.Width ?? CaptureEntry.DefaultWidth;
        var height = _options.Height ?? CaptureEntry.DefaultHeight;

        // Filming needs the browser's screencast; anything else only gains from DevTools where it is there
        // (an exact page size, the control's own picture in a still).
        _devTools = filmed ? Screencast.SessionOf(_driver) : TryDevTools(_driver);

        if (_devTools is null && !string.IsNullOrWhiteSpace(_options.InitScript))
            throw new CuelineException(
                $"SeleniumOptions.InitScript runs before the page's own scripts, which {_driver.GetType().Name} cannot do. " +
                "It needs a Chromium browser (Chrome or Edge).");

        await SizeAsync(width, height);

        if (_devTools is not null)
        {
            await PassForAnOrdinaryBrowserAsync();

            // Init scripts, as Playwright registers them: in every document from its first line, so the
            // application knows it is filmed before it draws, and the cursor survives a navigation.
            if (filmed)
            {
                await AddInitScriptAsync(BrowserScripts.Read(typeof(Scripts).Assembly, BrowserScripts.Filming));
                await AddInitScriptAsync(ScreencastRecording.Ticker);
            }

            if (!string.IsNullOrWhiteSpace(_options.InitScript))
                await AddInitScriptAsync(_options.InitScript);
        }

        _stage.DevTools = _devTools;

        // Covered whenever the picture leaves the browser (failure.png of a measuring run included), whatever the tempo — from the first frame of
        // the first document, and on a new take everything the last one covered.
        if (_log.Takes.Count == 0)
        {
            _stage.Covering = filmed || _options.FramesFolder is not null || RunFiles.ReportsFailure;

            await _stage.StartRedactionAsync(_options.Redact);
        }
        else
        {
            await _stage.MoveRedactionAsync();
        }

        if (!string.IsNullOrWhiteSpace(_options.Url))
            _driver.Navigate().GoToUrl(_options.Url);

        if (!filmed)
            return;

        // The scripts registered above reach the next document; the one in front of us gets them now.
        Scripts.Run(_driver, BrowserScripts.Filming, ScreencastRecording.Ticker + "\nreturn true;");

        _screencast = await Screencast.StartAsync(
            _devTools!,
            _options.Ffmpeg,
            _options.VideoDirectory!,
            TakeFiles.Unique(_log.Takes.Count),
            width,
            height,
            _options.Fps ?? ScreencastRecording.DefaultFps);

        _log.SlateEndedAtMs = await SlateCard.ClapInPageAsync(
            expression =>
            {
                Scripts.Run(_driver, BrowserScripts.Slate, $"return {expression};");
                return Task.CompletedTask;
            },
            _options.SlateHold,
            () => _log.NowMs,
            cancellationToken);
    }

    /// <summary>
    /// The page — not the window — made exactly the size of the picture. On Chromium through the
    /// DevTools protocol, as Playwright does it: a headless window's page is a few pixels smaller than
    /// the window, and the film would be cut from a picture that is not the size it was asked for.
    /// Elsewhere the window is grown by however much the page fell short.
    /// </summary>
    private async Task SizeAsync(int width, int height)
    {
        if (_devTools is not null)
        {
            await _devTools.SendCommand("Emulation.setDeviceMetricsOverride", new JsonObject
            {
                ["width"] = width,
                ["height"] = height,
                ["deviceScaleFactor"] = 1,
                ["mobile"] = false,
            });

            return;
        }

        _driver.Manage().Window.Size = new System.Drawing.Size(width, height);

        if (Scripts.Executor(_driver).ExecuteScript("return [innerWidth, innerHeight];") is IReadOnlyList<object> inner)
        {
            var dx = width - Convert.ToInt32(inner[0], CultureInfo.InvariantCulture);
            var dy = height - Convert.ToInt32(inner[1], CultureInfo.InvariantCulture);

            if (dx != 0 || dy != 0)
                _driver.Manage().Window.Size = new System.Drawing.Size(width + dx, height + dy);
        }
    }

    /// <summary>
    /// Headless Chrome calls itself <c>HeadlessChrome</c>, and some sites — from a
    /// build machine — answer that with an error page instead of the application. Playwright says
    /// <c>Chrome</c> instead, and so does this: the same browser, the name an ordinary one gives.
    /// </summary>
    private async Task PassForAnOrdinaryBrowserAsync()
    {
        if (Scripts.Executor(_driver).ExecuteScript("return navigator.userAgent;") is not string agent
            || !agent.Contains("HeadlessChrome", StringComparison.Ordinal))
            return;

        await _devTools!.SendCommand("Emulation.setUserAgentOverride", new JsonObject
        {
            ["userAgent"] = agent.Replace("HeadlessChrome", "Chrome", StringComparison.Ordinal),
        });
    }

    private async Task AddInitScriptAsync(string script)
        => await _devTools!.SendCommand("Page.addScriptToEvaluateOnNewDocument", new JsonObject { ["source"] = script });

    /// <summary>A DevTools session when the browser has one, for sizing the page exactly; none otherwise.</summary>
    private static DevToolsSession? TryDevTools(IWebDriver driver)
    {
        if (driver is not IDevTools devTools)
            return null;

        try
        {
            return devTools.GetDevToolsSession();
        }
        catch (Exception ex) when (ex is WebDriverException or InvalidOperationException or NotSupportedException or JsonException)
        {
            return null;
        }
    }

    private async Task CloseTakeAsync()
    {
        // Read before the recording is finished: the video holds its last picture up to this moment,
        // and finishing it takes time that is in no file.
        var closedAtMs = _log.NowMs;
        var recording = _screencast;

        _screencast = null;

        try
        {
            try
            {
                // The covered places are counted in the page, so the last of them are taken home before it goes.
                await _stage.PauseRedactionAsync();
            }
            finally
            {
                if (recording is not null)
                    await recording.DisposeAsync();
            }
        }
        finally
        {
            _log.Close(recording?.Path, closedAtMs, frames: recording?.Frames);

            try
            {
                _driver.Quit();
            }
            catch (WebDriverException)
            {
                // Already gone.
            }

            _driver.Dispose();
            _devTools = null;
        }
    }
}

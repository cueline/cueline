using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// A browser, opened and ready, with the camera already running.
/// <para>
/// Exists so that neither a story nor a test framework has to know how Playwright is started,
/// which options make recording work, or what has to be closed in what order for a video file to
/// come out whole.
/// </para>
/// </summary>
public sealed partial class PlaywrightSession : IStorySession<IPlaywrightStage>
{
    private readonly IPlaywright _playwright;
    private readonly IBrowser _browser;
    private readonly PlaywrightOptions _options;
    private readonly PlaywrightStage _stage;
    private readonly TakeLog _log = new();
    private readonly bool _lossless;

    private IBrowserContext _context;
    private ScreencastRecording? _screencast;

    private PlaywrightSession(
        IPlaywright playwright,
        IBrowser browser,
        IBrowserContext context,
        IPage page,
        PlaywrightStage stage,
        PlaywrightOptions options,
        bool lossless)
    {
        _playwright = playwright;
        _browser = browser;
        _context = context;
        _stage = stage;
        _options = options;
        _lossless = lossless;

        Page = page;
    }

    /// <summary>Opens a browser and, if asked for, starts recording.</summary>
    public static async Task<PlaywrightSession> StartAsync(PlaywrightOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        IBrowser browser;

        try
        {
            browser = await playwright.Chromium.LaunchAsync(new()
            {
                Headless = options.Headless,

                // The context's locale reaches Intl and Accept-Language, but Chromium draws its own
                // controls — the date field among them — in the language of its interface, which only
                // this flag sets.
                Args = options.Locale is null ? null : [$"--lang={options.Locale}"],
            });
        }
        catch (PlaywrightException failure) when (MissingBrowser.Explain(failure) is { } explained)
        {
            // A story run straight through dotnet test meets this without cueline render's check before it.
            playwright.Dispose();
            throw explained;
        }
        catch
        {
            playwright.Dispose();
            throw;
        }

        // Nobody gets a session to dispose when opening fails, so nothing may be left running: a
        // browser, its driver and a recording ffmpeg would outlive the test.
        PlaywrightSession? session = null;

        try
        {
            session = await OpenSessionAsync(playwright, browser, options);

            await session.RollAsync();
            await session.ClapAsync(cancellationToken);

            return session;
        }
        catch
        {
            await AbandonAsync(session, browser, playwright);
            throw;
        }
    }

    private static async Task<PlaywrightSession> OpenSessionAsync(IPlaywright playwright, IBrowser browser, PlaywrightOptions options)
    {
        var lossless = Lossless(options);
        var context = await OpenAsync(browser, options, lossless);
        var page = await context.NewPageAsync();

        await Filming.PrepareAsync(page, options.VideoDirectory is not null, options.InitScript);

        if (lossless)
            await page.AddInitScriptAsync(ScreencastRecording.Ticker);

        var stage = new PlaywrightStage(
            page, options.Tempo, options.ShowCursor, options.Highlight ?? Highlights.Default, options.Scroll ?? Scrolls.Default, options.Click, options.Outline);

        // Before the first page is opened, so what the project covers is covered from its first frame.
        // Covered whenever the picture leaves the browser, whatever the tempo: a measuring run leaves
        // failure.png when a step fails.
        stage.Covering = options.VideoDirectory is not null || options.FramesFolder is not null || RunFiles.ReportsFailure;

        await stage.StartRedactionAsync(options.Redact);

        if (!string.IsNullOrWhiteSpace(options.Url))
            await page.GotoAsync(options.Url);

        return new PlaywrightSession(playwright, browser, context, page, stage, options, lossless);
    }

    /// <summary>Lets go of what a session that failed to open had started, keeping the failure that matters.</summary>
    private static async Task AbandonAsync(PlaywrightSession? session, IBrowser browser, IPlaywright playwright)
    {
#pragma warning disable CA1031 // Do not catch general exception types: the opening failure is the one rethrown.
        try
        {
            // A session closes its browser and its driver itself, whatever happens on the way.
            if (session is not null)
            {
                await session.DisposeAsync();

                return;
            }

            await browser.CloseAsync();
        }
        catch (Exception)
        {
            // The browser may already be gone with the failure.
            if (session is not null)
                return;
        }
#pragma warning restore CA1031

        playwright.Dispose();
    }

    /// <summary>The page this session is on. Changes when a new take is opened.</summary>
    public IPage Page { get; private set; }

    /// <summary>Where stories are played and what page objects are given.</summary>
    public IPlaywrightStage Stage => _stage;

    bool IStorySession<IPlaywrightStage>.Filmed => VideoPath is not null;

    /// <summary>The page when a step failed. Elements found by locator are tagged only every 40 ms, so the covers are brought up to date first.</summary>
    async Task<bool> IStorySession<IPlaywrightStage>.PhotographAsync(string path)
    {
        await _stage.RefreshRedactionAsync();
        await Page.ScreenshotAsync(new() { Path = path, Timeout = FailureScreenshotTimeoutMs });

        return true;
    }

    /// <summary>How long a picture of the failed page may take before there is none.</summary>
    private const int FailureScreenshotTimeoutMs = 5_000;

    /// <summary>
    /// When recording began. Every time the recorder writes down is measured from here, and the
    /// renderer rebases them onto each take's own file.
    /// </summary>
    public DateTimeOffset RecordingStartedAt => _log.StartedAt;

    /// <summary>Every take, in order, once the session has been closed. See <see cref="Take"/>.</summary>
    public IReadOnlyList<Take> Takes => _log.Takes;

    /// <summary>
    /// Where the last video ended up, or <c>null</c> when nothing was recorded. Only answerable
    /// after the session is closed: a file is finished when its context is.
    /// </summary>
    public string? VideoPath => _log.LastVideo;

    /// <summary>
    /// Starts a new take: closes the current browser context and opens a fresh one.
    /// <para>
    /// This is how a story changes identity mid-film. A fresh context has no cookies and no session
    /// storage, so the previous sign-in is simply gone — nothing had to be clicked to make it
    /// happen, and no sign-out menu appears on camera. What the viewer sees is a cut.
    /// </para>
    /// <para>
    /// Call it from inside <see cref="Step.OffCamera(Func{Task})"/>. The time it takes is off the
    /// film by definition: it happens between two video files, so it is in neither of them.
    /// </para>
    /// <para>
    /// Everything the story holds keeps working, because page objects are given the stage rather
    /// than a page. Anything that kept a page of its own is now pointing at a closed context.
    /// </para>
    /// </summary>
    public async Task NewTakeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await CloseTakeAsync();

        _context = await OpenAsync(_browser, _options, _lossless);
        _log.Begin();

        Page = await _context.NewPageAsync();

        // Again, because a new take is a new context: new storage, and nothing the last one was
        // told. Without this the film's second half opens in the application's default language.
        await Filming.PrepareAsync(Page, _options.VideoDirectory is not null, _options.InitScript);

        if (_lossless)
            await Page.AddInitScriptAsync(ScreencastRecording.Ticker);

        _stage.MoveTo(Page);

        // Everything covered on the last take is covered on this one from its first frame.
        await _stage.MoveRedactionAsync();

        if (!string.IsNullOrWhiteSpace(_options.Url))
            await Page.GotoAsync(_options.Url);

        await RollAsync();
        await ClapAsync(cancellationToken);
    }

    /// <summary>
    /// How many places were covered over the whole run, or <c>null</c> when nothing was asked to be.
    /// See <see cref="Redaction"/>.
    /// </summary>
    public int? RedactedPlaces => _stage.RedactedPlaces;

    IReadOnlyList<Artifacts.UnreadSelector> IStorySession<IPlaywrightStage>.UnreadSelectors => _stage.UnreadSelectors;

    IReadOnlyList<string> IStorySession<IPlaywrightStage>.RedactionWarnings => _stage.RedactionWarnings;

    /// <summary>
    /// Photographs a step for the written guide: the whole page, and the control the step touched on
    /// its own. What <see cref="PlayOptions.TakeStill"/> is on a frames-only run.
    /// <para>
    /// The control is a second photograph of the same page, clipped, rather than a crop of the first —
    /// no picture library is needed, and nothing has moved in between: the step is over and the page is
    /// waiting for the next.
    /// </para>
    /// </summary>
    /// <param name="step">The step's number.</param>
    /// <param name="marks">The boxes the step touched, in the page's own pixels.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public Task<StepStill> TakeStillAsync(int step, IReadOnlyList<Mark> marks, CancellationToken cancellationToken = default)
        => StepStills.TakeAsync(
            _options.FramesFolder,
            nameof(PlaywrightOptions),
            step,
            marks,
            Page.ViewportSize is { } size ? (size.Width, size.Height) : null,
            path => Page.ScreenshotAsync(new() { Path = path }),
            async (path, crop) =>
            {
                await Page.ScreenshotAsync(new() { Path = path, Clip = new Clip { X = crop.X, Y = crop.Y, Width = crop.Width, Height = crop.Height } });

                return true;
            });

    /// <summary>Plays a story, with the timeline measured from the moment recording began.</summary>
    public Task<Timeline> PlayAsync(IEnumerable<Step> story, PlayOptions? options = null, CancellationToken cancellationToken = default)
        => Stage.PlayAsync(story, _log.Stamped(options), cancellationToken: cancellationToken);

    /// <summary>
    /// Closes everything, in the order that produces whole video files: the context first, because
    /// closing it is what finishes writing, and only then the browser.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        // Once only: a second close would close a closed context and dispose Playwright twice.
        if (Interlocked.Exchange(ref _closed, 1) != 0)
            return;

        try
        {
            await CloseTakeAsync();
        }
        finally
        {
            try
            {
                await _browser.CloseAsync();
            }
            finally
            {
                _playwright.Dispose();
            }
        }
    }

    private int _closed;
}

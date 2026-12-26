using OpenQA.Selenium;
using OpenQA.Selenium.DevTools;

namespace Cueline.Selenium;

/// <summary>The ordinary <see cref="ISeleniumStage"/>: one driver at a time, one tempo, one look.</summary>
public sealed class SeleniumStage : ISeleniumStage
{
    private readonly bool _drawn;
    private readonly Highlight _highlight;
    private readonly Scroll _scroll;
    private readonly ClickMark? _click;
    private readonly OutlineLook? _outline;
    private readonly Tempo _tempo;

    private ISeleniumLook _look;
    private Camera? _camera;
    private readonly HurryCount _hurrying = new();
    private RedactLook? _redactLook;
    private SeleniumRedactor? _redactor;
    private bool? _covering;

    /// <summary>A stage for one browser.</summary>
    /// <param name="driver">The browser to play in.</param>
    /// <param name="tempo">How fast to move; <see cref="Tempo.Human"/> when left out.</param>
    /// <param name="drawn">
    /// Whether to draw a cursor and compose the picture. False injects nothing at all. Left out, the
    /// stage draws only when the tempo has an audience.
    /// </param>
    /// <param name="highlight">How the target of each step is shown.</param>
    /// <param name="scroll">When the page travels to the target.</param>
    /// <param name="click">The ring a click leaves, or <c>null</c> for the red one.</param>
    /// <param name="outline">The outline's frame, or <c>null</c> for the default one. See <see cref="OutlineLook"/>.</param>
    public SeleniumStage(
        IWebDriver driver,
        Tempo? tempo = null,
        bool? drawn = null,
        Highlight highlight = Highlights.Default,
        Scroll scroll = Scrolls.Default,
        ClickMark? click = null,
        OutlineLook? outline = null)
    {
        ArgumentNullException.ThrowIfNull(driver);

        _tempo = tempo ?? Tempo.Human;
        _drawn = drawn ?? _tempo.HasAudience;
        _highlight = highlight;
        _scroll = scroll;
        _click = click;
        _outline = outline;

        Driver = driver;
        Cursor = _drawn ? new SeleniumCursor(driver, click) : ICursor.Hidden;
        _look = _drawn ? new SeleniumLook(driver, highlight, scroll, outline) : ISeleniumLook.Hidden;
    }

    /// <inheritdoc />
    public IWebDriver Driver { get; private set; }

    /// <inheritdoc />
    public Tempo Tempo => _hurrying.IsHurrying ? Tempo.Fast : _tempo;

    /// <inheritdoc />
    public ICursor Cursor { get; private set; }

    /// <summary>The look — and none at all while the run hurries through something cut from the film.</summary>
    public ISeleniumLook Look => _hurrying.IsHurrying ? ISeleniumLook.Hidden : _look;

    /// <inheritdoc />
    public Marks Marks { get; } = new();

    /// <summary>The camera filming this stage, for the stage's whole life — a new take needs no new camera.</summary>
    public ICamera Camera => _camera ??= new Camera(this);

    /// <summary>Moves to a new browser — a new take. The cursor and the look are made again for it.</summary>
    internal void MoveTo(IWebDriver next)
    {
        ArgumentNullException.ThrowIfNull(next);

        Driver = next;
        Cursor = _drawn ? new SeleniumCursor(next, _click) : ICursor.Hidden;
        _look = _drawn ? new SeleniumLook(next, _highlight, _scroll, _outline) : ISeleniumLook.Hidden;
    }

    /// <summary>
    /// The browser's DevTools session, on Chromium — what puts the covers into every document before the
    /// page's own scripts, and photographs a part of the page for an inset. Set by the session; <c>null</c>
    /// on a browser without one, or on a stage nobody gave one.
    /// </summary>
    internal DevToolsSession? DevTools { get; set; }

    /// <summary>
    /// Whether this stage covers what it is asked to: on a stage that draws, and on any run whose picture
    /// leaves the browser — a recording or the guide's stills — whatever its tempo. Set by the session.
    /// </summary>
    internal bool Covering
    {
        get => _covering ?? _drawn;
        set => _covering = value;
    }

    /// <summary>How many places were covered, or <c>null</c> when nothing was asked to be.</summary>
    internal int? RedactedPlaces => _redactor?.Places;

    /// <summary>The selectors the page could not read.</summary>
    internal IReadOnlyList<Artifacts.UnreadSelector> UnreadSelectors => _redactor?.Unread ?? [];

    /// <summary>What the render report has to warn about the covering.</summary>
    internal IReadOnlyList<string> RedactionWarnings => _redactor?.Warnings ?? [];

    private SeleniumRedactor Redactor => _redactor ??= new SeleniumRedactor(Driver, DevTools, _redactLook);

    /// <summary>
    /// How covered data looks, and what the project covers in every film — <c>look.redact</c> — set before
    /// the first step. Covers it from the first frame. Nothing at all on a run nobody watches.
    /// </summary>
    internal Task StartRedactionAsync(RedactLook? asked)
    {
        _redactLook = asked;

        if (!Covering || asked is not { CoversAnything: true })
            return Task.CompletedTask;

        return Redactor.StartAsync();
    }

    /// <summary>
    /// Covers what a step asked to be covered, from now to the end of the story. Nothing on a run nobody
    /// watches: a plain test run injects nothing into the application, covers included.
    /// </summary>
    public Task RedactAsync(IReadOnlyList<Redaction> redactions, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(redactions);

        if (!Covering || redactions.Count == 0)
            return Task.CompletedTask;

        return Redactor.AddAsync(redactions, cancellationToken);
    }

    /// <inheritdoc />
    public Task RefreshRedactionAsync(CancellationToken cancellationToken = default) => _redactor?.RefreshAsync(cancellationToken) ?? Task.CompletedTask;

    /// <summary>Stops visiting covered places, before the browser they are in is closed.</summary>
    internal Task PauseRedactionAsync() => _redactor?.StopAsync() ?? Task.CompletedTask;

    /// <summary>Covers in a new take's browser everything that was covered in the last one.</summary>
    internal Task MoveRedactionAsync() => _redactor?.MoveToAsync(Driver, DevTools) ?? Task.CompletedTask;

    /// <inheritdoc />
    public IDisposable Hurry() => _hurrying.Begin();
}

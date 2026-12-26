using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>The ordinary <see cref="IPlaywrightStage"/>: one page at a time, one tempo, one look.</summary>
public sealed class PlaywrightStage : IPlaywrightStage
{
    private readonly bool _drawn;
    private readonly Highlight _highlight;
    private readonly ClickMark? _click;
    private readonly OutlineLook? _outline;
    private readonly Scroll _scroll;

    private readonly Tempo _tempo;
    private IPlaywrightLook _look;
    private Camera? _camera;
    private readonly HurryCount _hurrying = new();
    private RedactLook? _redactLook;
    private PlaywrightRedactor? _redactor;
    private bool? _covering;

    /// <summary>
    /// A stage for one page.
    /// <para>
    /// One flag rather than a cursor and a look handed in ready-made, because the page can change
    /// underneath: opening a new take replaces it, and both are bound to the page they draw into.
    /// Given finished ones, the stage would keep drawing into a page nobody is looking at any more.
    /// </para>
    /// </summary>
    /// <param name="page">The page to play on.</param>
    /// <param name="tempo">How fast to move; <see cref="Tempo.Human"/> when left out.</param>
    /// <param name="drawn">
    /// Whether to draw a cursor and compose the picture. False injects nothing at all into the
    /// application, which is what a plain test run wants. Left out, the stage draws only when the
    /// tempo has an audience — a run that exists to set up state leaves the application untouched.
    /// </param>
    /// <param name="highlight">How the target of each step is shown. See <see cref="Cueline.Highlight"/>.</param>
    /// <param name="scroll">When the page travels to the target. See <see cref="Cueline.Scroll"/>.</param>
    /// <param name="click">The ring a click leaves, or <c>null</c> for the red one. See <see cref="ClickMark"/>.</param>
    /// <param name="outline">The outline's frame, or <c>null</c> for the default one. See <see cref="OutlineLook"/>.</param>
    public PlaywrightStage(
        IPage page,
        Tempo? tempo = null,
        bool? drawn = null,
        Highlight highlight = Highlights.Default,
        Scroll scroll = Scrolls.Default,
        ClickMark? click = null,
        OutlineLook? outline = null)
    {
        ArgumentNullException.ThrowIfNull(page);

        _click = click;
        _outline = outline;

        _tempo = tempo ?? Tempo.Human;
        _drawn = drawn ?? _tempo.HasAudience;
        _highlight = highlight;
        _scroll = scroll;

        Page = page;
        Cursor = _drawn ? new PlaywrightCursor(page, click) : ICursor.Hidden;
        _look = _drawn ? new PlaywrightLook(page, highlight, scroll, outline) : IPlaywrightLook.Hidden;
    }

    /// <inheritdoc />
    public IPage Page { get; private set; }

    /// <inheritdoc />
    public Tempo Tempo => _hurrying.IsHurrying ? Cueline.Tempo.Fast : _tempo;

    /// <inheritdoc />
    public ICursor Cursor { get; private set; }

    /// <summary>
    /// How the picture is composed around the action — and nothing at all while the run is
    /// hurrying, because a stretch that gets cut out of the film has no picture to compose.
    /// <para>
    /// Answered rather than stored, so that a take opened in the middle of off-camera work leaves
    /// nothing behind: the look that comes back afterwards is the one bound to the page the run is
    /// on now, not the one bound to the page it was on when the hurry began.
    /// </para>
    /// </summary>
    public IPlaywrightLook Look => _hurrying.IsHurrying ? IPlaywrightLook.Hidden : _look;

    /// <inheritdoc />
    public Marks Marks { get; } = new();

    /// <summary>
    /// The camera filming this stage. One for the stage's whole life: it asks the stage for the
    /// page, the cursor and the look every time, so a new take needs no new camera.
    /// </summary>
    public ICamera Camera => _camera ??= new Camera(this);

    /// <summary>
    /// Moves to a new page — a new take.
    /// <para>
    /// Everything that asks the stage for a page gets the new one from here on, which is the whole
    /// reason page objects are given a stage rather than a page. The cursor and the look are made
    /// again, because the old ones draw into a page that has been closed.
    /// </para>
    /// </summary>
    internal void MoveTo(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        Page = page;
        Cursor = _drawn ? new PlaywrightCursor(page, _click) : ICursor.Hidden;
        _look = _drawn ? new PlaywrightLook(page, _highlight, _scroll, _outline) : IPlaywrightLook.Hidden;
    }

    /// <summary>
    /// How covered data looks, and what the project covers in every film — <c>look.redact</c> — set
    /// before the first step. Covers it from the first frame. Nothing at all on a run nobody watches.
    /// </summary>
    internal Task StartRedactionAsync(RedactLook? asked)
    {
        _redactLook = asked;

        if (!Covering || asked is not { CoversAnything: true })
            return Task.CompletedTask;

        return (_redactor ??= new PlaywrightRedactor(Page, _redactLook)).StartAsync();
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

        return (_redactor ??= new PlaywrightRedactor(Page, _redactLook)).AddAsync(redactions, cancellationToken);
    }

    /// <summary>
    /// Whether this stage covers what it is asked to: on a stage that draws, and on any run whose
    /// picture leaves the browser — a recording or the guide's stills — whatever its tempo. A run
    /// filmed at setting-up speed draws no cursor, and must still cover. Set by the session.
    /// </summary>
    internal bool Covering
    {
        get => _covering ?? _drawn;
        set => _covering = value;
    }

    /// <inheritdoc />
    public Task RefreshRedactionAsync(CancellationToken cancellationToken = default) => _redactor?.RefreshAsync(cancellationToken) ?? Task.CompletedTask;

    /// <summary>How many places were covered, or <c>null</c> when nothing was asked to be.</summary>
    internal int? RedactedPlaces => _redactor?.Places;

    /// <summary>The selectors the page could not read.</summary>
    internal IReadOnlyList<Artifacts.UnreadSelector> UnreadSelectors => _redactor?.Unread ?? [];

    /// <summary>What the render report has to warn about the covering.</summary>
    internal IReadOnlyList<string> RedactionWarnings => _redactor?.Warnings ?? [];

    /// <summary>Stops looking for covered elements, before the page they are on is closed.</summary>
    internal Task PauseRedactionAsync() => _redactor?.StopAsync() ?? Task.CompletedTask;

    /// <summary>Covers on a new take's page everything that was covered on the last one.</summary>
    internal Task MoveRedactionAsync() => _redactor?.MoveToAsync(Page) ?? Task.CompletedTask;

    /// <inheritdoc />
    public IDisposable Hurry() => _hurrying.Begin();
}

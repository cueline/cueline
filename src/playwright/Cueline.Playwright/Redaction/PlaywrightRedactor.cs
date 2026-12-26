using Cueline.Artifacts;

using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// Covers data in a browser page before it is recorded: <c>look.redact</c>, and whatever a step asks
/// for with <c>.Redact(...)</c>. See <see cref="Redaction"/>.
/// <para>
/// The covering happens in the page — <c>redact.js</c> lays a block, or a blur, over every element,
/// field and piece of text it is told about and measures them again before every paint — so the
/// screencast, a still for the guide and an inset photographed from the page all see the cover, and
/// none of them ever held what was under it.
/// </para>
/// <para>
/// Selectors, patterns and rectangles are the page's own business and are covered in the frame they
/// first appear in. An element a story finds with a locator is found by Playwright, not by the page,
/// so it is looked for again every <see cref="PollMs"/> while the story plays, at the start of every
/// step and before every picture; the page then keeps covering it until the element itself goes away.
/// Data that must never show for a single frame is better named by a selector or a pattern.
/// </para>
/// </summary>
internal sealed class PlaywrightRedactor
{
    /// <summary>How often an element found by a locator is looked for again while the story plays.</summary>
    internal const int PollMs = 40;

    private const string Binding = "__cuelineRedacted";

    private readonly RedactLook _look;
    private readonly List<Func<object>> _elements = [];
    private readonly List<object> _scripts = [];
    private readonly HashSet<string> _places = new(StringComparer.Ordinal);
    private readonly List<UnreadSelector> _unread = [];
    private readonly SemaphoreSlim _finding = new(1, 1);
    private readonly PagePoll _poll;

    private IPage _page;
    private bool _injected;

    /// <summary>A redactor for one page, covering in the given style.</summary>
    public PlaywrightRedactor(IPage page, RedactLook? look)
    {
        _page = page ?? throw new ArgumentNullException(nameof(page));
        _look = look ?? RedactLook.Default;
        _poll = new PagePoll(PollMs, () => TagAsync(quiet: true));
    }

    /// <summary>
    /// How many distinct places were covered, or <c>null</c> when nothing was ever asked to be.
    /// Counted across navigations and takes.
    /// </summary>
    public int? Places
    {
        get
        {
            if (!_injected)
                return null;

            lock (_places)
                return _places.Count;
        }
    }

    /// <summary>The selectors the page could not read, each with where it was named.</summary>
    public IReadOnlyList<UnreadSelector> Unread => _unread;

    /// <summary>What the render report has to warn about the covering: every frame covered whole.</summary>
    public IReadOnlyList<string> Warnings
    {
        get
        {
            lock (_places)
                return PageRedactions.FrameWarnings(_places);
        }
    }

    /// <summary>
    /// Covers what the project covers in every film, from the first frame — before the page has
    /// loaded anything, because the init script runs before the page's own.
    /// </summary>
    public Task StartAsync()
    {
        if (!_look.CoversAnything)
            return Task.CompletedTask;

        return AddScriptAsync(PageRedactions.ProjectSettings(_look), _look.Selectors, RedactionOrigin.Project);
    }

    /// <summary>Covers more, from now to the end of the story.</summary>
    public async Task AddAsync(IReadOnlyList<Redaction> redactions, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(redactions);
        cancellationToken.ThrowIfCancellationRequested();

        var (settings, found) = PageRedactions.Split(_look, redactions, "a locator");

        // The locators first: a pattern the page refuses throws below, and the picture of the failed
        // step has to have this step's covers. Under the same lock the poll reads them by: added while it loops, the list would change
        // under it and the poll would stop for good.
        await _finding.WaitAsync(cancellationToken);

        try
        {
            _elements.AddRange(found);
        }
        finally
        {
            _finding.Release();
        }

        await AddScriptAsync(
            settings, [.. redactions.Where(r => r.Kind == RedactionKind.Selector).Select(r => r.Value!)], RedactionOrigin.Step);

        if (_elements.Count > 0)
            _poll.Start();

        await RefreshAsync(cancellationToken);
    }

    /// <summary>
    /// Finds every element a locator names again and brings every cover up to date at once — before a
    /// picture, so an element drawn a moment ago is covered in it.
    /// </summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_injected)
            return;

        await TagAsync(quiet: false);

        await BrowserScript.DrawAsync(
            () => _page.EvaluateAsync("() => window.__cuelineRedact && window.__cuelineRedact.update()"));
    }

    /// <summary>Stops looking for elements, before the page is closed: a new take, or the end of the run.</summary>
    public Task StopAsync() => _poll.StopAsync();

    /// <summary>
    /// Moves to a new take's page and covers everything there that was covered on the last one: the
    /// project's covers and every step's so far. A new take is a new context with nothing injected.
    /// </summary>
    public async Task MoveToAsync(IPage next)
    {
        ArgumentNullException.ThrowIfNull(next);

        await StopAsync();

        _page = next;

        if (!_injected)
            return;

        _injected = false;

        var again = _scripts.ToArray();

        _scripts.Clear();

        foreach (var script in again)
            await AddScriptAsync(script, [], RedactionOrigin.Step);

        if (_elements.Count > 0)
            _poll.Start();
    }

    private async Task AddScriptAsync(object settings, IReadOnlyList<string> selectors, string from)
    {
        await EnsureAsync();

        _scripts.Add(settings);

        var script = $"window.__cuelineRedact && window.__cuelineRedact.configure({PageRedactions.ToJson(settings)});";

        // On the context, so a tab the application opens is covered too.
        await _page.Context.AddInitScriptAsync(script);

        string[][]? answer = null;

        await BrowserScript.DrawAsync(async () => answer = await _page.EvaluateAsync<string[][]>(
            $"selectors => {{ {script} var r = window.__cuelineRedact; return r ? [r.refused(), r.unread(selectors)] : [[], []]; }}",
            selectors));

        // The frames already on the page: the init script reaches only documents loaded from now on.
        await InFramesAsync(script);

        foreach (var selector in answer?[1] ?? [])
        {
            var unread = new UnreadSelector(selector, from);

            if (!_unread.Contains(unread))
                _unread.Add(unread);
        }

        // .NET read the pattern when the story or the project was loaded; JavaScript is the one that
        // matches it. One it cannot read would cover nothing, without a word.
        if (answer?[0] is { Length: > 0 } refused)
            throw PageRedactions.Unreadable(refused);
    }

    private async Task EnsureAsync()
    {
        if (_injected)
            return;

        _injected = true;

        // The count comes back through a binding rather than being read at the end, because a page
        // that navigates takes its own count with it.
        await _page.Context.ExposeFunctionAsync<string>(Binding, key =>
        {
            lock (_places)
                _places.Add(key);
        });

        var script = BrowserScripts.Read(typeof(BrowserScript).Assembly, BrowserScripts.Redact);

        await _page.Context.AddInitScriptAsync(script);
        await BrowserScript.DrawAsync(() => _page.EvaluateAsync(script));
        await InFramesAsync(script);
    }

    /// <summary>Runs a script in every frame of the page but the main one.</summary>
    private async Task InFramesAsync(string script)
    {
        // A copy: the page's own list changes as frames come and go while this one is awaited.
        foreach (var frame in _page.Frames.ToArray())
        {
            if (frame == _page.MainFrame)
                continue;

            try
            {
                await BrowserScript.DrawAsync(() => frame.EvaluateAsync(script));
            }
            catch (PlaywrightException) when (frame.IsDetached)
            {
                // Gone from the page, with whatever it showed.
            }
        }
    }

    /// <summary>
    /// Asks Playwright for every element the story named and tags it for the page to cover.
    /// <para>
    /// Quiet while polling: a page halfway through a navigation, or a page object not ready yet, is
    /// tried again in a moment. Before a picture it is not — a cover that could not be put in place
    /// there is a picture that shows what it was meant to hide.
    /// </para>
    /// </summary>
    private async Task TagAsync(bool quiet)
    {
        if (_elements.Count == 0 || _page.IsClosed)
            return;

        await _finding.WaitAsync();

        try
        {
            foreach (var find in _elements)
            {
                try
                {
                    if (find() is not ILocator locator)
                        throw new CuelineException(
                            "A redaction in a browser story has to find an ILocator. Use .Redact(() => locator).");

                    await BrowserScript.DrawAsync(() => locator.EvaluateAllAsync<int>(
                        "els => window.__cuelineRedact ? window.__cuelineRedact.tag(els) : 0"));
                }
                catch (Exception) when (quiet)
                {
                    // Tried again at the next poll, and properly before the next picture.
                }
            }
        }
        finally
        {
            _finding.Release();
        }
    }
}

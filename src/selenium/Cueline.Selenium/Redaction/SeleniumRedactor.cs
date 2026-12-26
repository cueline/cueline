using System.Text.Json.Nodes;

using Cueline.Artifacts;

using OpenQA.Selenium;
using OpenQA.Selenium.DevTools;

namespace Cueline.Selenium;

/// <summary>
/// Covers data in a page Selenium drives before it is recorded: <c>look.redact</c>, and whatever a step
/// asks for with <c>.Redact(...)</c>. See <see cref="Redaction"/>.
/// <para>
/// With <c>redact.js</c>: the covers are
/// laid in the page and measured again before every paint, so the screencast, a still for the guide and
/// an inset photographed from the page all see the cover, and none of them ever held what was under it.
/// </para>
/// <para>
/// What WebDriver does not have is made the way the rest of this package makes it. On Chromium the
/// script and every cover asked for so far go into every document the page loads, through the DevTools
/// protocol, as Playwright's init scripts do — covered in the frame the document first paints. Elsewhere
/// they are put into the page again every <see cref="PollMs"/>, so a new document is covered a moment
/// after it appears (recording needs Chromium anyway; a frames-only run brings every cover up to date
/// before each picture). And where Playwright hands each covered place back through a binding, here the
/// page keeps them in a list and every visit takes the list home.
/// </para>
/// </summary>
internal sealed partial class SeleniumRedactor
{
    /// <summary>How often the page is visited while the story plays — Playwright's own interval.</summary>
    internal const int PollMs = 40;

    private readonly RedactLook _look;
    private readonly List<Func<object>> _elements = [];
    private readonly List<object> _settings = [];
    private readonly HashSet<string> _places = new(StringComparer.Ordinal);
    private readonly List<UnreadSelector> _unread = [];
    private readonly SortedSet<string> _missed = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _unchecked = new(StringComparer.Ordinal);
    private readonly List<string> _checkWarnings = [];
    private readonly SemaphoreSlim _visiting = new(1, 1);
    private readonly PagePoll _poll;

    private IWebDriver _driver;
    private DevToolsSession? _devTools;
    private bool _injected;

    /// <summary>A redactor for one browser, covering in the given style.</summary>
    /// <param name="driver">The browser.</param>
    /// <param name="devTools">Its DevTools session, on Chromium; <c>null</c> elsewhere.</param>
    /// <param name="look">How covered data looks, or <c>null</c> for <see cref="RedactLook.Default"/>.</param>
    public SeleniumRedactor(IWebDriver driver, DevToolsSession? devTools, RedactLook? look)
    {
        _driver = driver ?? throw new ArgumentNullException(nameof(driver));
        _devTools = devTools;
        _look = look ?? RedactLook.Default;
        _poll = new PagePoll(PollMs, () => VisitAsync(quiet: true, update: false));
    }

    /// <summary>
    /// How many distinct places were covered, or <c>null</c> when nothing was ever asked to be. Counted
    /// across navigations and takes.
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

    /// <summary>
    /// What the render report has to warn about the covering: every frame covered whole, and every check of
    /// the frames that could not be made.
    /// </summary>
    public IReadOnlyList<string> Warnings
    {
        get
        {
            lock (_places)
                return [.. PageRedactions.FrameWarnings(_places), .. _checkWarnings];
        }
    }

    /// <summary>Covers what the project covers in every film, from the first frame.</summary>
    public Task StartAsync()
    {
        if (!_look.CoversAnything)
            return Task.CompletedTask;

        return AddSettingsAsync(PageRedactions.ProjectSettings(_look), _look.Selectors, RedactionOrigin.Project);
    }

    /// <summary>Covers more, from now to the end of the story.</summary>
    public async Task AddAsync(IReadOnlyList<Redaction> redactions, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(redactions);
        cancellationToken.ThrowIfCancellationRequested();

        var (more, found) = PageRedactions.Split(_look, redactions, "a By");

        // The elements first: a pattern the page refuses throws below, and the picture of the failed
        // step has to have this step's covers. Under the same lock the visits read them by: added while one loops, the list would change
        // under it and the polling would stop for good.
        await _visiting.WaitAsync(cancellationToken);

        try
        {
            _elements.AddRange(found);
        }
        finally
        {
            _visiting.Release();
        }

        await AddSettingsAsync(
            more, [.. redactions.Where(r => r.Kind == RedactionKind.Selector).Select(r => r.Value!)], RedactionOrigin.Step);

        await RefreshAsync(cancellationToken);
    }

    /// <summary>
    /// Finds every element a story named again and brings every cover up to date at once — before a
    /// picture, so an element drawn a moment ago is covered in it.
    /// </summary>
    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return _injected ? VisitAsync(quiet: false, update: true) : Task.CompletedTask;
    }

    /// <summary>
    /// Stops visiting the page, before its browser is closed — a new take, or the end of the run — and
    /// takes the last covered places home.
    /// </summary>
    public async Task StopAsync()
    {
        await _poll.StopAsync();

        if (!_injected)
            return;

        await VisitAsync(quiet: true, update: false);

        await _visiting.WaitAsync();

        try
        {
            CheckFrames();
        }
        finally
        {
            _visiting.Release();
        }
    }

    /// <summary>
    /// Moves to a new take's browser and covers everything there that was covered in the last one: the
    /// project's covers and every step's so far. A new take is a new browser with nothing in it.
    /// </summary>
    public async Task MoveToAsync(IWebDriver next, DevToolsSession? nextDevTools)
    {
        ArgumentNullException.ThrowIfNull(next);

        await StopAsync();

        _driver = next;
        _devTools = nextDevTools;

        if (!_injected)
            return;

        await RegisterAsync();
        await ApplyAsync([], RedactionOrigin.Step);

        _poll.Start();
    }

    private async Task AddSettingsAsync(object more, IReadOnlyList<string> selectors, string from)
    {
        _injected = true;

        // Under the lock a visit reads them by, for the same reason as the elements.
        await _visiting.WaitAsync();

        try
        {
            _settings.Add(more);
        }
        finally
        {
            _visiting.Release();
        }

        await RegisterAsync();
        await ApplyAsync(selectors, from);

        _poll.Start();
    }

    /// <summary>
    /// On Chromium, the script and every cover so far go into every document the page loads from now on,
    /// before the page's own scripts. Each registration applies only what the ones before it did not.
    /// </summary>
    private async Task RegisterAsync()
    {
        if (_devTools is null)
            return;

        // Without it Chrome does not run the script in a frame the page loads: its data is filmed uncovered
        // until the next step visits the frames. Harmless when the session has it already.
        await _devTools.SendCommand("Page.enable", new JsonObject());

        await _devTools.SendCommand("Page.addScriptToEvaluateOnNewDocument", new JsonObject
        {
            ["source"] = BrowserScripts.Read(typeof(Scripts).Assembly, BrowserScripts.Redact) + "\n" + Apply(),
        });
    }

    /// <summary>
    /// Puts every cover into the page in front of us now. .NET read the patterns when the story or the
    /// project was loaded; JavaScript is the one that matches them, and one it cannot read would cover
    /// nothing without a word.
    /// </summary>
    private async Task ApplyAsync(IReadOnlyList<string> selectors, string from)
    {
        IReadOnlyList<object>? answer = null;

        await _visiting.WaitAsync();

        try
        {
            answer = Scripts.Draw(
                _driver,
                BrowserScripts.Redact,
                Apply() + "\nreturn [window.__cuelineRedact.refused(), window.__cuelineRedact.unread(arguments[0])];",
                selectors.Cast<object>().ToList()) as IReadOnlyList<object>;

            // Here and not in the poll: switching frames under the story's own commands would break them.
            CoverLoadedFrames();
        }
        finally
        {
            _visiting.Release();
        }

        if (answer is not [IEnumerable<object> refused, IEnumerable<object> unread])
            return;

        foreach (var selector in unread)
        {
            var named = new UnreadSelector(Convert.ToString(selector, System.Globalization.CultureInfo.InvariantCulture)!, from);

            if (!_unread.Contains(named))
                _unread.Add(named);
        }

        if (refused.Any())
            throw PageRedactions.Unreadable(refused);
    }

    /// <summary>
    /// One visit to the page: every cover put back if the document is new, every element the story named
    /// found and tagged for the page to cover, and the places covered since the last visit taken home.
    /// <para>
    /// Quiet while polling: a page halfway through a navigation, or a page object not ready yet, is tried
    /// again in a moment. Before a picture it is not — a cover that could not be put in place there is a
    /// picture that shows what it was meant to hide.
    /// </para>
    /// </summary>
    private async Task VisitAsync(bool quiet, bool update)
    {
        await _visiting.WaitAsync();

        try
        {
            Visit(quiet, update, quiet);

            // Before a picture, and never from the poll: a story inside a frame leaves the main page's
            // elements to be found there too. What the story handed over from its frame is not there.
            if (update)
            {
                OnMainPage(() => Visit(quiet, update, tagQuiet: true));

                // Here and not in the poll: switching frames under the story's own commands would break them.
                WatchFrames();
            }
        }
        finally
        {
            _visiting.Release();
        }
    }

    /// <summary>A visit to the document the browser is in now.</summary>
    private void Visit(bool quiet, bool update, bool tagQuiet)
    {
        var queries = new List<object>();

        foreach (var find in _elements)
        {
            try
            {
                if (Tag(find, tagQuiet) is { } query)
                    queries.Add(query);
            }
            catch (Exception) when (tagQuiet)
            {
                // Tried again at the next visit, and properly before the next picture.
            }
        }

        IReadOnlyList<object>? answer;

        try
        {
            answer = Scripts.Draw(
                _driver,
                BrowserScripts.Redact,
                Apply() + """

                var r = window.__cuelineRedact, unread = [];
                arguments[0].forEach(function (q) {
                    try {
                        var found = [];
                        if (q[0] === "xpath") {
                            var hits = document.evaluate(q[1], document, null, XPathResult.ORDERED_NODE_SNAPSHOT_TYPE, null);
                            for (var i = 0; i < hits.snapshotLength; i++) found.push(hits.snapshotItem(i));
                        } else {
                            found = Array.prototype.slice.call(document.querySelectorAll(q[1]));
                        }
                        r.tag(found);
                    } catch (e) { unread.push(q[1]); }
                });
                if (arguments[1]) r.update();
                var keys = window.__cuelineRedactedKeys || [];
                window.__cuelineRedactedKeys = [];
                return [keys, unread];
                """,
                queries,
                update) as IReadOnlyList<object>;
        }
        catch (Exception) when (quiet)
        {
            // A poll that fails is tried again at the next visit, and properly before the next picture.
            return;
        }
        catch (UnhandledAlertException)
        {
            // The application is asking something. The page stands still until the story answers, its
            // covers with it, and no picture can be taken of it meanwhile.
            return;
        }

        if (!quiet && answer is [_, IReadOnlyList<object> { Count: > 0 } unread])
            throw new CuelineException(
                $"The page cannot read what a redaction looks for: {string.Join(", ", unread.Select(u => $"\"{u}\""))}. " +
                "It would cover nothing.");

        if (answer is [IEnumerable<object> keys, _])
        {
            lock (_places)
            {
                foreach (var key in keys)
                    _places.Add(Convert.ToString(key, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);
            }
        }
    }
}

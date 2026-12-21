using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// A look drawn into the page under test. See <see cref="IPlaywrightLook"/> for why it is drawn rather than
/// arranged by the recorder.
/// </summary>
public sealed class PlaywrightLook : IPlaywrightLook
{
    private readonly IPage _page;
    private readonly string _style;
    private readonly string _scroll;
    private readonly object _outline;
    private bool _injected;

    /// <summary>A look bound to one page.</summary>
    /// <param name="page">The page to draw into.</param>
    /// <param name="highlight">How the target of each step is shown.</param>
    /// <param name="scroll">When the page travels to the target.</param>
    /// <param name="outline">The outline's frame, or <c>null</c> for <see cref="OutlineLook.Default"/>.</param>
    public PlaywrightLook(IPage page, Highlight highlight = Highlights.Default, Scroll scroll = Scrolls.Default, OutlineLook? outline = null)
    {
        _page = page ?? throw new ArgumentNullException(nameof(page));
        _style = highlight.Name();
        _scroll = scroll.Name();
        _outline = (outline ?? OutlineLook.Default).Script;
    }

    /// <inheritdoc />
    public async Task ScrollToAsync(ILocator locator, TimeSpan duration, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(locator);

        await EnsureAsync();

        // Evaluated on the locator rather than the page, so the script is handed the element itself.
        // Handing over a selector instead would mean resolving it twice and getting a different
        // element the second time in exactly the case that matters — a list that has just grown.
        await locator.EvaluateAsync(
            "(el, [ms, mode]) => window.__cuelineLook.scrollTo(el, ms, mode)",
            new object[] { (int)duration.TotalMilliseconds, _scroll });
    }

    /// <inheritdoc />
    public async Task LightAsync(ILocator locator, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(locator);

        await EnsureAsync();
        await locator.EvaluateAsync(
            "(el, [style, outline]) => window.__cuelineLook.light(el, style, outline)",
            new object[] { _style, _outline });
    }

    /// <inheritdoc />
    public async Task ReleaseAsync(CancellationToken cancellationToken = default)
    {
        if (!_injected)
            return;

        // Called at the end of a step, and the step may well have navigated: a new document starts
        // with nothing lit, so a release that loses its document has nothing left to undo.
        await BrowserScript.DrawAsync(
            () => _page.EvaluateAsync("() => window.__cuelineLook && window.__cuelineLook.release()"));
    }

    private async Task EnsureAsync()
    {
        if (_injected)
            return;

        _injected = true;

        await BrowserScript.InjectAsync(_page, BrowserScripts.Look);
    }

}

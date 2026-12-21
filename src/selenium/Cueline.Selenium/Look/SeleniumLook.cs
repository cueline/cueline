using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// How the picture is composed around what is about to happen, in a page Selenium drives: the page
/// travels to the target and the target is lit, by <c>look.js</c>. A run nobody watches uses
/// <see cref="ISeleniumLook.Hidden"/> and injects nothing.
/// </summary>
public sealed class SeleniumLook : ISeleniumLook
{
    private readonly IWebDriver _driver;
    private readonly string _style;
    private readonly string _scroll;
    private readonly IReadOnlyDictionary<string, object> _outline;
    private bool _used;

    /// <summary>A look drawn into the page <paramref name="driver"/> is on.</summary>
    /// <param name="driver">The browser to draw into.</param>
    /// <param name="highlight">How the target of each step is shown.</param>
    /// <param name="scroll">When the page travels to the target.</param>
    /// <param name="outline">The outline's frame, or <c>null</c> for <see cref="OutlineLook.Default"/>.</param>
    public SeleniumLook(IWebDriver driver, Highlight highlight = Highlights.Default, Scroll scroll = Scrolls.Default, OutlineLook? outline = null)
    {
        _driver = driver ?? throw new ArgumentNullException(nameof(driver));
        _style = highlight.Name();
        _scroll = scroll.Name();
        _outline = (outline ?? OutlineLook.Default).Script;
    }

    /// <summary>
    /// Travels the page until the element sits in the middle of whatever shows it, over
    /// <paramref name="duration"/>. Returns once it is there: the script hands back a promise and
    /// WebDriver waits for it.
    /// </summary>
    public Task ScrollToAsync(IWebElement element, TimeSpan duration, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(element);

        _used = true;

        Scripts.Run(
            _driver, BrowserScripts.Look, "return window.__cuelineLook.scrollTo(arguments[0], arguments[1], arguments[2]);",
            element, (int)duration.TotalMilliseconds, _scroll);

        return Task.CompletedTask;
    }

    /// <summary>Dims everything except one element, or outlines it — the project's <c>look.highlight</c>.</summary>
    public Task LightAsync(IWebElement element, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(element);

        _used = true;

        Scripts.Run(_driver, BrowserScripts.Look, "window.__cuelineLook.light(arguments[0], arguments[1], arguments[2]);", element, _style, _outline);

        return Task.CompletedTask;
    }

    /// <summary>Lets the light back up. Called when a step ends, not when its action does.</summary>
    public Task ReleaseAsync(CancellationToken cancellationToken = default)
    {
        if (!_used)
            return Task.CompletedTask;

        // The step may well have navigated, and a new document starts with nothing lit.
        Scripts.Draw(_driver, BrowserScripts.Look, "window.__cuelineLook && window.__cuelineLook.release();");

        return Task.CompletedTask;
    }
}

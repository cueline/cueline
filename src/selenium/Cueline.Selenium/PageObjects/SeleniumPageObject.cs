using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace Cueline.Selenium;

/// <summary>
/// A screen, named in the words the product uses, on Selenium, with the page-object helpers on the
/// story's camera.
/// <para>
/// Describe a screen with <see cref="By"/>: it is looked up anew on every call, on whatever page the
/// stage is on by then, which is what keeps a page object working across a navigation and a new take.
/// An <see cref="IWebElement"/> works too, for the page it was found on.
/// </para>
/// <para>
/// <b>Inheriting is a convenience, not a requirement.</b> A page object with a base class of its own
/// takes an <see cref="ICamera"/> and calls <c>camera.ClickAsync(by)</c>; a single line of Selenium goes
/// on camera with <c>element.OnCamera(camera)</c>. All three make the same film.
/// </para>
/// </summary>
public abstract class SeleniumPageObject
{
    /// <inheritdoc cref="SeleniumPageObject"/>
    protected SeleniumPageObject(ISeleniumStage stage) => Stage = stage ?? throw new ArgumentNullException(nameof(stage));

    /// <summary>Where this screen is being played out.</summary>
    protected ISeleniumStage Stage { get; }

    /// <summary>The driver as it is right now. Always asked for fresh — a new take is a new driver.</summary>
    protected IWebDriver Driver => Stage.Driver;

    /// <summary>Clicks, with the cursor travelling there first and a ring where it lands. Waits until it can take the click.</summary>
    protected Task ClickAsync(By by, CancellationToken cancellationToken = default) => Stage.Camera.ClickAsync(by, cancellationToken);

    /// <inheritdoc cref="ClickAsync(By, CancellationToken)"/>
    protected Task ClickAsync(IWebElement element, CancellationToken cancellationToken = default) => Stage.Camera.ClickAsync(element, cancellationToken);

    /// <summary>
    /// Clicks, then types one character at a time — the only way Cueline fills a field: a whole value
    /// appearing at once looks like a paste and teaches the viewer nothing.
    /// </summary>
    protected Task TypeAsync(By by, string text, CancellationToken cancellationToken = default) => Stage.Camera.TypeAsync(by, text, cancellationToken);

    /// <inheritdoc cref="TypeAsync(By, string, CancellationToken)"/>
    protected Task TypeAsync(IWebElement element, string text, CancellationToken cancellationToken = default) => Stage.Camera.TypeAsync(element, text, cancellationToken);

    /// <summary>Takes the cursor to something and leaves it there, without clicking: "look at this".</summary>
    protected Task PointAtAsync(By by, CancellationToken cancellationToken = default) => Stage.Camera.PointAtAsync(by, cancellationToken);

    /// <inheritdoc cref="PointAtAsync(By, CancellationToken)"/>
    protected Task PointAtAsync(IWebElement element, CancellationToken cancellationToken = default) => Stage.Camera.PointAtAsync(element, cancellationToken);

    /// <summary>Lights something without travelling to it or clicking it. See <see cref="ICamera.LightAsync"/>.</summary>
    protected Task LightAsync(By by, CancellationToken cancellationToken = default) => Stage.Camera.LightAsync(by, cancellationToken);

    /// <inheritdoc cref="LightAsync(By, CancellationToken)"/>
    protected Task LightAsync(IWebElement element, CancellationToken cancellationToken = default) => Stage.Camera.LightAsync(element, cancellationToken);

    /// <summary>Finds an element, waiting for it to exist.</summary>
    protected IWebElement Find(By by) => Wait().Until(d => d.FindElement(by));

    /// <summary>Waits until something is on screen. WebDriver only waits by blocking, so the wait runs off the caller's thread.</summary>
    protected Task ExpectVisibleAsync(By by, CancellationToken cancellationToken = default)
        => Task.Run(() => Wait().Until(d => d.FindElement(by).Displayed, cancellationToken), cancellationToken);

    /// <summary>Waits until something is gone — hidden, or not there at all.</summary>
    protected Task ExpectHiddenAsync(By by, CancellationToken cancellationToken = default)
        => Task.Run(
            () => Wait().Until(
                d =>
                {
                    var found = d.FindElements(by);

                    return found.Count == 0 || !found[0].Displayed;
                },
                cancellationToken),
            cancellationToken);

    private WebDriverWait Wait()
    {
        var wait = new WebDriverWait(Driver, ElementTarget.Patience);

        wait.IgnoreExceptionTypes(typeof(NoSuchElementException), typeof(StaleElementReferenceException));

        return wait;
    }
}

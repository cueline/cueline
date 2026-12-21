using System.Collections.ObjectModel;
using System.Globalization;

using OpenQA.Selenium;
using OpenQA.Selenium.Interactions;
using OpenQA.Selenium.Support.UI;

namespace Cueline.Selenium;

/// <summary>
/// A Selenium element, as the <see cref="Camera"/> films it — found from an <see cref="IWebElement"/>
/// already in hand, or from a <see cref="By"/> looked up on the stage's driver every time it is needed.
/// <para>
/// Everything WebDriver-specific about putting an action on camera lives here: waiting until the
/// element can take a click, travelling the page to it before it is measured, lighting it, and moving
/// and clicking WebDriver's own pointer — the only one the page reacts to — while the drawn cursor
/// travels with it. The camera decides the order, the same one it keeps on Playwright and on the
/// desktop, which is what makes the films the same.
/// </para>
/// </summary>
internal sealed class ElementTarget : ICameraTarget
{
    /// <summary>How long an element is given to become clickable or visible, as Playwright's default.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly Func<IWebDriver, IWebElement> _find;
    private readonly string _described;

    private ElementTarget(Func<IWebDriver, IWebElement> find, string described)
    {
        _find = find;
        _described = described;
    }

    /// <summary>An element already found. It belongs to the page it was found on.</summary>
    public static ElementTarget Of(IWebElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return new ElementTarget(_ => element, "the element");
    }

    /// <summary>
    /// An element found anew on every call, on whatever page the stage is on by then — the way a
    /// Playwright locator behaves, and the safe way to describe a screen in a page object.
    /// </summary>
    public static ElementTarget Of(By by)
    {
        ArgumentNullException.ThrowIfNull(by);

        // Found once per call; the camera's own waits are what try again.
        return new ElementTarget(driver => driver.FindElement(by), by.ToString());
    }

    /// <summary>
    /// Waits until a click would land on the element and do something: displayed, enabled, and — once it
    /// is on screen — not covered at its middle by anything else. The click itself lands on a point, and
    /// a point does not wait.
    /// </summary>
    public Task ReadyForClickAsync(IScene scene, CancellationToken cancellationToken = default)
    {
        var driver = DriverOf(scene);

        Until(driver, "could take a click", d =>
        {
            var element = _find(d);

            return element.Displayed
                && element.Enabled
                && true.Equals(Scripts.Executor(d).ExecuteScript(Reachable, element));
        });

        return Task.CompletedTask;
    }

    /// <summary>
    /// The box of an element that is on screen by the time it is measured: the page travelled there
    /// gracefully first when somebody is watching, then brought into view for certain — a box measured
    /// below the fold is a coordinate a click lands on nothing at.
    /// </summary>
    public async Task<TargetBox> FrameAsync(IScene scene, CancellationToken cancellationToken = default)
    {
        var stage = StageOf(scene);
        var driver = stage.Driver;
        var element = Until<IWebElement?>(driver, "was on screen", d =>
        {
            var found = _find(d);

            return found.Displayed ? found : null;
        })!;

        await stage.Look.ScrollToAsync(element, stage.Tempo.ScrollDuration, cancellationToken);

        var box = Scripts.Executor(driver).ExecuteScript(Measure, element) as ReadOnlyCollection<object>
            ?? throw new CuelineException("The element's box could not be measured.");

        var x = Number(box[0]);
        var y = Number(box[1]);
        var width = Number(box[2]);
        var height = Number(box[3]);

        if (width <= 0 && height <= 0)
            throw new CuelineException(
                "This element is visible but has no box on screen, so there is nowhere to send the cursor. " +
                "An element with no size usually means the selector matched a wrapper rather than the thing inside it.");

        // The middle worked out in single precision, as Playwright measures, so the same element sends
        // the cursor to the same point on both — see TargetBox.Centre.
        return new TargetBox(x, y, width, height)
        {
            Centre = ((float)x + ((float)width / 2), (float)y + ((float)height / 2)),
        };
    }

    /// <inheritdoc />
    public Task LightAsync(IScene scene, CancellationToken cancellationToken = default)
    {
        var stage = StageOf(scene);

        return stage.Look.LightAsync(_find(stage.Driver), cancellationToken);
    }

    /// <summary>
    /// WebDriver's pointer, travelling for as long as the drawn cursor does, so the page sees a hover on
    /// the way rather than a jump. In its own command, started after the drawn cursor's script — see
    /// <see cref="SeleniumCursor.MoveToAsync"/>.
    /// </summary>
    public Task MovePointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default)
    {
        var stage = StageOf(scene);
        var travel = stage.Tempo.CursorTravel > TimeSpan.Zero ? stage.Tempo.CursorTravel : TimeSpan.Zero;
        var driver = stage.Driver;

        return Task.Run(() => new Actions(driver, travel).MoveToLocation(Pixel(x), Pixel(y)).Perform(), cancellationToken);
    }

    /// <summary>A click where the pointer already is — at the point the drawn cursor pressed.</summary>
    public Task ClickPointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default)
    {
        var driver = StageOf(scene).Driver;

        new Actions(driver, TimeSpan.Zero).MoveToLocation(Pixel(x), Pixel(y)).Click().Perform();

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ClearAsync(IScene scene, CancellationToken cancellationToken = default)
    {
        _find(StageOf(scene).Driver).Clear();

        return Task.CompletedTask;
    }

    /// <summary>One character at a time, into what has the focus — the element, clicked a moment ago.</summary>
    public Task TypeAsync(IScene scene, string text, CancellationToken cancellationToken = default)
    {
        var stage = StageOf(scene);

        return Typing.EachAsync(text, stage.Tempo, character => new Actions(stage.Driver).SendKeys(character).Perform(), cancellationToken);
    }

    private const string Reachable = """
        const el = arguments[0];
        const box = el.getBoundingClientRect();
        if (box.bottom < 0 || box.top > innerHeight || box.right < 0 || box.left > innerWidth) return true;
        const hit = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
        return !hit || hit === el || el.contains(hit) || hit.contains(el);
        """;

    private const string Measure = """
        const el = arguments[0];
        const inView = b => b.top >= 0 && b.left >= 0 && b.bottom <= innerHeight && b.right <= innerWidth;
        if (!inView(el.getBoundingClientRect())) el.scrollIntoView({ block: 'center', inline: 'center' });
        const box = el.getBoundingClientRect();
        return [box.x, box.y, box.width, box.height];
        """;


    /// <summary>
    /// Waits for a condition on the element, and when it never comes says which element, what it was
    /// waited for, and where the browser was — a timeout alone leaves nobody knowing which page it was on.
    /// </summary>
    private T Until<T>(IWebDriver driver, string what, Func<IWebDriver, T> condition)
    {
        try
        {
            return Wait(driver).Until(condition);
        }
        catch (WebDriverTimeoutException ex)
        {
            string where;

            try
            {
                where = $"'{driver.Title}' at {driver.Url}";
            }
            catch (WebDriverException)
            {
                where = "a page that could not be asked where it was";
            }

            throw new CuelineException(
                $"Waited {Patience.TotalSeconds:0} s for {_described} until it {what}, on {where}.", ex);
        }
    }

    private static WebDriverWait Wait(IWebDriver driver)
    {
        var wait = new WebDriverWait(driver, Patience);

        wait.IgnoreExceptionTypes(typeof(NoSuchElementException), typeof(StaleElementReferenceException));

        return wait;
    }

    private static int Pixel(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static double Number(object value) => Convert.ToDouble(value, CultureInfo.InvariantCulture);

    private static IWebDriver DriverOf(IScene scene) => StageOf(scene).Driver;

    /// <summary>
    /// The Selenium stage behind the scene. An element lives in a browser Selenium drives, and only
    /// a Selenium stage has one — any other camera handed one is a mistake worth naming.
    /// </summary>
    private static ISeleniumStage StageOf(IScene scene) => scene.As<ISeleniumStage>(
        "A Selenium element can only be filmed by the camera of a Selenium stage.",
        "Use the Camera of the Selenium test or page object.");
}

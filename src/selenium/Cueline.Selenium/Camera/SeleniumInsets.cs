using System.Collections.ObjectModel;
using System.Globalization;

using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// Insets photographed from a page Selenium drives during the run: the element a narration is talking
/// about, boxed, on the living page, found by a <see cref="By"/> or an element.
/// <code>
/// .Inset(InsetSource.Element(() => Shop.SearchBox), InsetPosition.Right)
/// .Inset(InsetSource.Element(() => Shop.SearchForm, highlight: () => Shop.SearchBox))
/// </code>
/// <para>
/// The element is handed over as a function, like everything that touches the page in a story: the
/// story is read once without a browser. A <see cref="By"/> does not know which browser it is for, so the
/// picture is taken in the browser the story is playing in by then (<see cref="InsetSource.CaptureOn"/>).
/// </para>
/// <para>
/// The same picture as on Playwright: the element with some of the page round it, the window slid rather
/// than cut where it meets the edge of the page, and the box drawn when the film is cut, never on the page.
/// On Chromium (what recording needs) it is a clip of the page through the DevTools protocol, as
/// Playwright takes it; elsewhere it is WebDriver's own picture of the element, with no room round it.
/// </para>
/// </summary>
public static class SeleniumInsets
{
    extension(InsetSource)
    {
        /// <summary>A part of the page around one element, with the element boxed.</summary>
        /// <param name="element">What finds the element, asked when the picture is taken.</param>
        /// <param name="highlight">Whether to draw a box around it.</param>
        /// <param name="padding">How much of the page around it to keep, in pixels.</param>
        public static InsetSource Element(Func<By> element, bool highlight = true, int padding = InsetSource.DefaultPadding)
        {
            ArgumentNullException.ThrowIfNull(element);
            ArgumentOutOfRangeException.ThrowIfNegative(padding);

            return InsetSource.CaptureOn(scene =>
            {
                var driver = DriverOf(scene);
                var target = Find(driver, element());

                return ShootAsync(scene, driver, target, highlight ? target : null, padding);
            });
        }

        /// <summary>
        /// A part of the page — a whole form, a toolbar — with one element inside it boxed: the search form
        /// with its input highlighted, say. The picture is the region and a little room; the box is on the
        /// element.
        /// </summary>
        /// <param name="region">What finds what the picture shows, asked when it is taken.</param>
        /// <param name="highlight">What finds the element inside it to box.</param>
        /// <param name="padding">How much of the page around the region to keep, in pixels.</param>
        public static InsetSource Element(Func<By> region, Func<By> highlight, int padding = InsetSource.DefaultPadding)
        {
            ArgumentNullException.ThrowIfNull(region);
            ArgumentNullException.ThrowIfNull(highlight);
            ArgumentOutOfRangeException.ThrowIfNegative(padding);

            return InsetSource.CaptureOn(scene =>
            {
                var driver = DriverOf(scene);

                return ShootAsync(scene, driver, Find(driver, region()), Find(driver, highlight()), padding);
            });
        }

        /// <summary>
        /// A part of the page around an element already found, with the element boxed. It belongs to the
        /// page it was found on; a <see cref="By"/> is found anew in whatever page the story is on by then.
        /// </summary>
        /// <param name="element">The element, found when the picture is taken.</param>
        /// <param name="highlight">Whether to draw a box around it.</param>
        /// <param name="padding">How much of the page around it to keep, in pixels.</param>
        public static InsetSource Element(Func<IWebElement> element, bool highlight = true, int padding = InsetSource.DefaultPadding)
        {
            ArgumentNullException.ThrowIfNull(element);
            ArgumentOutOfRangeException.ThrowIfNegative(padding);

            return InsetSource.CaptureOn(scene =>
            {
                var target = element();

                return ShootAsync(scene, DriverOf(scene), target, highlight ? target : null, padding);
            });
        }

        /// <summary>A region already found, with one element inside it boxed. See the <see cref="By"/> one.</summary>
        /// <param name="region">What the picture shows, found when it is taken.</param>
        /// <param name="highlight">The element inside it to box.</param>
        /// <param name="padding">How much of the page around the region to keep, in pixels.</param>
        public static InsetSource Element(Func<IWebElement> region, Func<IWebElement> highlight, int padding = InsetSource.DefaultPadding)
        {
            ArgumentNullException.ThrowIfNull(region);
            ArgumentNullException.ThrowIfNull(highlight);
            ArgumentOutOfRangeException.ThrowIfNegative(padding);

            return InsetSource.CaptureOn(scene => ShootAsync(scene, DriverOf(scene), region(), highlight(), padding));
        }
    }

    private static async Task<InsetPicture> ShootAsync(IScene scene, IWebDriver driver, IWebElement region, IWebElement? highlight, int padding)
    {
        var box = VisibleBox(driver, region);
        var marked = highlight is null ? (Box?)null : Measure(driver, highlight);

        // Bringing the element into view moved what is covered: the covers follow before the picture.
        await scene.RefreshRedactionAsync();

        if ((scene as SeleniumStage)?.DevTools is not { } devTools)
            return ShootElement(region, box, marked);

        var (left, width) = InsetWindow.Along(box.X, box.Width, padding, box.ViewportWidth);
        var (top, height) = InsetWindow.Along(box.Y, box.Height, padding, box.ViewportHeight);

        var png = await PageClip.ShootAsync(devTools, left, top, width, height)
            ?? throw new CuelineException("The browser took no picture of the page for the inset.");

        return InsetFrame.Of(InsetPicture.FromPng(png), left, top, width, PageBox(marked));
    }

    /// <summary>
    /// The element as WebDriver photographs it, on a browser with no DevTools: exactly the element, with
    /// the box placed inside it.
    /// </summary>
    private static InsetPicture ShootElement(IWebElement region, Box box, Box? marked)
    {
        var picture = InsetPicture.FromPng(((ITakesScreenshot)region).GetScreenshot().AsByteArray);

        return InsetFrame.Of(picture, box.X, box.Y, box.Width, PageBox(marked));
    }

    /// <summary>
    /// Where the element is in the visible page. One outside it is brought into view first — this scrolls
    /// the page, so photograph elements that are already on screen when the page is the one being recorded.
    /// </summary>
    private static Box VisibleBox(IWebDriver driver, IWebElement element)
    {
        if (!element.Displayed)
            throw new CuelineException("The element an inset was asked to photograph is not on the page, or not visible.");

        return Measure(driver, element, bringIntoView: true);
    }

    private static Box Measure(IWebDriver driver, IWebElement element, bool bringIntoView = false)
    {
        var box = Scripts.Executor(driver).ExecuteScript(MeasureScript, element, bringIntoView) as ReadOnlyCollection<object>
            ?? throw new CuelineException(
                "The element an inset was asked to photograph could not be measured: it is in a frame from another " +
                "site, and the page cannot say where that is.");

        return new Box(Number(box[0]), Number(box[1]), Number(box[2]), Number(box[3]), Number(box[4]), Number(box[5]));
    }

    /// <summary>An element's box on the page, as the inset arithmetic takes it, or <c>null</c> for none.</summary>
    private static (double X, double Y, double Width, double Height)? PageBox(Box? box)
        => box is { } b ? (b.X, b.Y, b.Width, b.Height) : null;

    private static IWebElement Find(IWebDriver driver, By by)
    {
        ArgumentNullException.ThrowIfNull(by);

        return driver.FindElements(by).FirstOrDefault()
            ?? throw new CuelineException($"The element an inset was asked to photograph is not on the page: nothing matches {by}.");
    }

    /// <summary>
    /// The driver behind the scene. A <see cref="By"/> is found in a browser Selenium drives, and only a
    /// Selenium stage has one.
    /// </summary>
    private static IWebDriver DriverOf(IScene scene) => scene.As<ISeleniumStage>(
        "A Selenium inset can only be photographed on a Selenium stage.",
        "Photograph it from a Selenium story.").Driver;

    private static double Number(object value) => Convert.ToDouble(value, CultureInfo.InvariantCulture);

    /// <summary>
    /// The element in the visible part of the whole page, with every frame it is in added up: the picture is
    /// of the page, not of the frame. Scrolled to at once, whatever the page's own scrolling, so it is
    /// measured where it stays.
    /// </summary>
    private const string MeasureScript = """
        const el = arguments[0];
        const measure = () => {
            const box = el.getBoundingClientRect();
            let x = box.x, y = box.y, w = window, whole = true;
            for (;;) {
                whole = whole && x >= 0 && y >= 0 && x + box.width <= w.innerWidth && y + box.height <= w.innerHeight;
                if (w === w.parent) return { whole, at: [x, y, box.width, box.height, w.innerWidth, w.innerHeight] };
                const frame = w.frameElement;
                if (!frame) return null;
                const outer = frame.getBoundingClientRect(), style = w.parent.getComputedStyle(frame);
                x += outer.x + frame.clientLeft + parseFloat(style.paddingLeft);
                y += outer.y + frame.clientTop + parseFloat(style.paddingTop);
                w = w.parent;
            }
        };
        let found = measure();
        if (found && arguments[1] && !found.whole) {
            el.scrollIntoView({ block: 'center', inline: 'center', behavior: 'instant' });
            found = measure();
        }
        return found && found.at;
        """;

    private readonly record struct Box(double X, double Y, double Width, double Height, double ViewportWidth, double ViewportHeight);
}

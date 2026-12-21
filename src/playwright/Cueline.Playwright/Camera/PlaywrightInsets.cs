using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// Insets photographed from a browser page during the run: the element a narration is talking
/// about, boxed, on the living page.
/// <code>
/// .Inset(InsetSource.Element(() => Shop.SearchBox), InsetPosition.Right)
/// .Inset(InsetSource.Screen(() => Stage.Page, highlight: () => Shop.SearchBox))
/// </code>
/// <para>
/// The element is handed over as a function, like everything that touches the page in a story: the
/// story is read once without a browser, and a locator asked for then would fail that reading.
/// </para>
/// <para>
/// The box is drawn when the film is cut, not on the page. A box drawn on the page would be filmed
/// too — and the page being photographed is often the very page being recorded.
/// </para>
/// </summary>
public static class PlaywrightInsets
{
    extension(InsetSource)
    {
        /// <summary>
        /// A part of the page around one element, with the element boxed.
        /// </summary>
        /// <param name="element">The element, found when the picture is taken.</param>
        /// <param name="highlight">Whether to draw a box around it.</param>
        /// <param name="padding">How much of the page around it to keep, in pixels.</param>
        public static InsetSource Element(Func<ILocator> element, bool highlight = true, int padding = InsetSource.DefaultPadding)
        {
            ArgumentNullException.ThrowIfNull(element);
            ArgumentOutOfRangeException.ThrowIfNegative(padding);

            return InsetSource.Capture(async () =>
            {
                var target = element();

                return await ShootRegionAsync(target, highlight ? target : null, padding);
            });
        }

        /// <summary>
        /// A part of the page — a whole form, a toolbar — with one element inside it boxed: the
        /// search form with its input highlighted, say. The picture is the region and a little room;
        /// the box is on the element.
        /// </summary>
        /// <param name="region">What the picture shows, found when it is taken.</param>
        /// <param name="highlight">The element inside it to box.</param>
        /// <param name="padding">How much of the page around the region to keep, in pixels.</param>
        public static InsetSource Element(Func<ILocator> region, Func<ILocator> highlight, int padding = InsetSource.DefaultPadding)
        {
            ArgumentNullException.ThrowIfNull(region);
            ArgumentNullException.ThrowIfNull(highlight);
            ArgumentOutOfRangeException.ThrowIfNegative(padding);

            return InsetSource.Capture(() => ShootRegionAsync(region(), highlight(), padding));
        }

        /// <summary>
        /// The whole visible page, optionally with one element on it boxed.
        /// </summary>
        /// <param name="page">The page to photograph — another tab, often, while the film shows code.</param>
        /// <param name="highlight">The element to box, or <c>null</c> for none.</param>
        public static InsetSource Screen(Func<IPage> page, Func<ILocator>? highlight = null)
        {
            ArgumentNullException.ThrowIfNull(page);

            return InsetSource.Capture(() => ShootScreenAsync(page(), highlight?.Invoke()));
        }
    }

    private static async Task<InsetPicture> ShootRegionAsync(ILocator region, ILocator? highlight, int padding)
    {
        var page = region.Page;
        var box = await VisibleBoxAsync(region);
        var marked = highlight is null ? null : await highlight.BoundingBoxAsync();
        var viewport = await ViewportAsync(page);

        var (left, width) = InsetWindow.Along(box.X, box.Width, padding, viewport.Width);
        var (top, height) = InsetWindow.Along(box.Y, box.Height, padding, viewport.Height);

        var png = await page.ScreenshotAsync(new()
        {
            Clip = new Clip { X = (float)left, Y = (float)top, Width = (float)width, Height = (float)height },
        });

        return InsetFrame.Of(InsetPicture.FromPng(png), left, top, width, PageBox(marked));
    }

    private static async Task<InsetPicture> ShootScreenAsync(IPage page, ILocator? highlight)
    {
        var box = highlight is null ? null : await VisibleBoxAsync(highlight);
        var viewport = await ViewportAsync(page);
        var shot = InsetPicture.FromPng(await page.ScreenshotAsync());

        return InsetFrame.Of(shot, 0, 0, viewport.Width, PageBox(box));
    }

    /// <summary>
    /// Where the element is in the visible page. One outside it is brought into view first — this
    /// scrolls the page, so photograph elements that are already on screen when the page is the one
    /// being recorded.
    /// </summary>
    private static async Task<LocatorBoundingBoxResult> VisibleBoxAsync(ILocator element)
    {
        var box = await element.BoundingBoxAsync()
            ?? throw new CuelineException(
                "The element an inset was asked to photograph is not on the page, or not visible.");

        var viewport = await ViewportAsync(element.Page);

        if (box.Y >= 0 && box.X >= 0 && box.Y + box.Height <= viewport.Height && box.X + box.Width <= viewport.Width)
            return box;

        await element.ScrollIntoViewIfNeededAsync();

        return await element.BoundingBoxAsync()
            ?? throw new CuelineException("The element an inset was asked to photograph went away while it was brought into view.");
    }

    private static async Task<(double Width, double Height)> ViewportAsync(IPage page)
    {
        if (page.ViewportSize is { } size)
            return (size.Width, size.Height);

        var measured = await page.EvaluateAsync<double[]>("() => [innerWidth, innerHeight]");

        return (measured[0], measured[1]);
    }

    /// <summary>An element's box on the page, as the inset arithmetic takes it, or <c>null</c> for none.</summary>
    private static (double X, double Y, double Width, double Height)? PageBox(LocatorBoundingBoxResult? box)
        => box is null ? null : (box.X, box.Y, box.Width, box.Height);
}

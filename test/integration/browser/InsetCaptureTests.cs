namespace Cueline.Browser.Tests;

/// <summary>
/// Insets photographed from a live page: the element a narration talks about, boxed.
/// </summary>
[Collection(BrowserCollection.Name)]
public class InsetCaptureTests(Browser browser) : BrowserTest(browser)
{
    private const string Box =
        "<button data-testid=\"go\" style=\"position:absolute;left:300px;top:200px;width:120px;height:40px\">Go</button>";

    /// <summary>
    /// Why: "show it beside, on the living organism, in a frame, as a picture with highlighting" — the
    /// element is photographed with some of the page round it, and the box to draw sits exactly on
    /// the element in the picture's own pixels.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Photographs_the_element_with_room_round_it_and_a_box_on_it()
    {
        var (page, _) = await ShowAsync(Box, drawn: false);

        var picture = await InsetSource.Element(() => page.GetByTestId("go"), padding: 40).Take!();

        Assert.Equal((200, 120), (picture.Width, picture.Height));
        Assert.Equal(new PixelRect(40, 40, 120, 40), picture.Highlight);
    }

    /// <summary>
    /// Why: an inset of the whole page with one element boxed — for showing where on the screen
    /// a selector lands while the film shows the code.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Photographs_the_whole_page_with_the_element_boxed()
    {
        var (page, _) = await ShowAsync(Box, drawn: false);

        var picture = await InsetSource.Screen(() => page, highlight: () => page.GetByTestId("go")).Take!();

        Assert.Equal((1280, 720), (picture.Width, picture.Height));
        Assert.Equal(new PixelRect(300, 200, 120, 40), picture.Highlight);
    }

    /// <summary>
    /// Why: the review found the search box photographed with half a logo and "Searc" round it. The
    /// way to show a field cleanly is to photograph what it belongs to — its form — and box the field
    /// inside it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Photographs_a_region_and_boxes_one_element_inside_it()
    {
        var (page, _) = await ShowAsync(
            "<form id=\"f\" style=\"position:absolute;left:200px;top:100px;width:400px;height:60px\">" +
            "<input id=\"q\" style=\"position:absolute;left:10px;top:10px;width:300px;height:40px;box-sizing:border-box\"></form>",
            drawn: false);

        var picture = await InsetSource.Element(() => page.Locator("#f"), highlight: () => page.Locator("#q")).Take!();

        Assert.Equal((440, 100), (picture.Width, picture.Height));
        Assert.Equal(new PixelRect(30, 30, 300, 40), picture.Highlight);
        Assert.Equal(1, picture.Density);
    }

    /// <summary>
    /// Why: an element against the edge of the page used to lose its room on that side and sit
    /// off-centre. The window keeps its size and slides along the page instead.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Keeps_all_the_room_round_an_element_at_the_edge_of_the_page()
    {
        var (page, _) = await ShowAsync(
            "<button data-testid=\"edge\" style=\"position:absolute;left:4px;top:4px;width:100px;height:30px\">Edge</button>",
            drawn: false);

        var picture = await InsetSource.Element(() => page.GetByTestId("edge")).Take!();

        Assert.Equal((140, 70), (picture.Width, picture.Height));
        Assert.Equal(new PixelRect(4, 4, 100, 30), picture.Highlight);
    }

    /// <summary>
    /// Why: the box is drawn when the film is cut, never on the page — the page being photographed is
    /// often the one being recorded, and a box drawn there would be filmed too.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Leaves_the_page_exactly_as_it_was()
    {
        var (page, _) = await ShowAsync(Box, drawn: false);
        var before = await page.ContentAsync();

        await InsetSource.Element(() => page.GetByTestId("go")).Take!();

        Assert.Equal(before, await page.ContentAsync());
    }
}

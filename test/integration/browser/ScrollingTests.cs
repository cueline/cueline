namespace Cueline.Browser.Tests;

/// <summary>
/// Whether an element that needs scrolling to is actually reached.
/// <para>
/// This is the one thing in Cueline that cannot be argued from a mock. Playwright calls an element
/// "visible" as soon as it has a box on the page, whether or not that box is anywhere near the
/// viewport — so a button three thousand pixels down is visible, reports a bounding box, and
/// a mouse click sent to that coordinate <b>does nothing and raises nothing</b>. Every claim below
/// is about the browser's behaviour, so the browser is what makes it.
/// </para>
/// </summary>
[Collection(BrowserCollection.Name)]
public class ScrollingTests(Browser browser) : BrowserTest(browser)
{
    private sealed class Screen(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task PressFarAsync() => ClickAsync(Page.GetByTestId("far"));

        public Task TypeIntoFarFieldAsync(string text) => TypeAsync(Page.GetByTestId("field"), text);

        public Task LookAtFarAsync() => PointAtAsync(Page.GetByTestId("far"));
    }

    [Fact]
    public async Task Reaches_a_button_far_below_the_fold()
    {
        var (page, stage) = await ShowAsync(Tall);

        await new Screen(stage).PressFarAsync();

        Assert.Equal("pressed", await page.GetByTestId("far").TextContentAsync());
    }

    /// <summary>
    /// The same claim on a run nobody is watching. Reaching the element is correctness, not
    /// presentation: a story run as a plain test has to pass for the same reasons the film does.
    /// </summary>
    [Fact]
    public async Task Reaches_it_with_nobody_watching_too()
    {
        var (page, stage) = await ShowAsync(Tall, drawn: false);

        await new Screen(stage).PressFarAsync();

        Assert.Equal("pressed", await page.GetByTestId("far").TextContentAsync());
    }

    [Fact]
    public async Task Types_into_a_field_below_the_fold()
    {
        var (page, stage) = await ShowAsync(Tall);

        await new Screen(stage).TypeIntoFarFieldAsync("Ada");

        Assert.Equal("Ada", await page.GetByTestId("field").InputValueAsync());
    }

    /// <summary>
    /// Pointing at something is the "look at this" gesture, and it is worthless if the thing is off
    /// screen when the narrator says it.
    /// </summary>
    [Fact]
    public async Task Brings_what_it_points_at_into_the_picture()
    {
        var (page, stage) = await ShowAsync(Tall);

        await new Screen(stage).LookAtFarAsync();

        var box = await page.GetByTestId("far").BoundingBoxAsync();

        Assert.NotNull(box);
        Assert.InRange(box!.Y, 0, 720 - box.Height);
    }

    /// <summary>
    /// Not merely inside the viewport — near the middle of it. An element at the very bottom edge
    /// is technically in view and useless on camera, and a sticky footer over it is
    /// indistinguishable from a missed click.
    /// </summary>
    [Fact]
    public async Task Puts_it_near_the_middle_rather_than_just_inside_the_edge()
    {
        var (page, stage) = await ShowAsync(Tall);

        await new Screen(stage).LookAtFarAsync();

        var box = await page.GetByTestId("far").BoundingBoxAsync();

        Assert.InRange(box!.Y + (box.Height / 2), 300, 420);
    }

    /// <summary>
    /// An element inside a pane that scrolls, with the page itself not scrolling at all. Moving the
    /// window would leave it exactly where it was — the silent version of this whole bug.
    /// </summary>
    [Fact]
    public async Task Scrolls_the_pane_that_holds_it_rather_than_the_window()
    {
        var (page, stage) = await ShowAsync(
            """
            <div id="pane" style="height:300px;overflow-y:auto">
              <div style="height:2000px">filler</div>
              <button data-testid="far" onclick="this.textContent='pressed'">press me</button>
            </div>
            """);

        await new Screen(stage).PressFarAsync();

        Assert.Equal("pressed", await page.GetByTestId("far").TextContentAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.pageYOffset"));
    }

    /// <summary>
    /// A header pinned over the top of the page. Centring the element is what keeps it out from
    /// under it; scrolling it merely into view would put it exactly where the header is.
    /// </summary>
    [Fact]
    public async Task Does_not_leave_it_under_a_pinned_header()
    {
        var (page, stage) = await ShowAsync(
            """
            <div style="position:fixed;top:0;left:0;right:0;height:80px;background:#222"></div>
            <div style="height:3000px">filler</div>
            <button data-testid="far" onclick="this.textContent='pressed'">press me</button>
            <div style="height:3000px">filler</div>
            """);

        await new Screen(stage).PressFarAsync();

        Assert.Equal("pressed", await page.GetByTestId("far").TextContentAsync());
    }

    [Fact]
    public async Task Leaves_a_page_that_needs_no_scrolling_where_it_is()
    {
        var (page, stage) = await ShowAsync(
            """<button data-testid="far" onclick="this.textContent='pressed'">press me</button>""");

        await new Screen(stage).PressFarAsync();

        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.pageYOffset"));
    }

    /// <summary>
    /// Something pinned to the screen — a sidebar, a chat panel — is where it is whatever the page
    /// does. Scrolling the page to "centre" it moves everything except the thing being centred, and
    /// on film that is the whole picture sliding for no reason.
    /// </summary>
    [Fact]
    public async Task Does_not_scroll_the_page_for_something_pinned_to_the_screen()
    {
        var (page, stage) = await ShowAsync(
            """
            <div style="height:3000px">filler</div>
            <button data-testid="far" style="position:fixed;left:10px;bottom:10px"
                    onclick="this.textContent='pressed'">press me</button>
            <div style="height:3000px">filler</div>
            """);

        await page.EvaluateAsync("() => window.scrollTo(0, 1500)");

        await new Screen(stage).PressFarAsync();

        Assert.Equal("pressed", await page.GetByTestId("far").TextContentAsync());
        Assert.Equal(1500, await page.EvaluateAsync<int>("() => Math.round(window.pageYOffset)"));
    }

    /// <summary>
    /// The default: a target the viewer can already see is reached by the cursor alone. The page
    /// moving under it on every step is the whole picture changing for nothing — on film that is
    /// both restless and expensive.
    /// </summary>
    [Fact]
    public async Task Leaves_a_target_already_in_view_where_it_is()
    {
        var (page, stage) = await ShowAsync(Visible);

        await new Screen(stage).PressFarAsync();

        Assert.Equal("pressed", await page.GetByTestId("far").TextContentAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => Math.round(window.pageYOffset)"));
    }

    /// <summary>Asked for: every target to the middle, even one already in view.</summary>
    [Fact]
    public async Task Centres_a_target_already_in_view_when_asked_to()
    {
        var (page, stage) = await ShowAsync(Visible, scroll: Scroll.Center);

        await new Screen(stage).PressFarAsync();

        Assert.True(await page.EvaluateAsync<int>("() => Math.round(window.pageYOffset)") > 0);
    }

    /// <summary>
    /// On screen is not the same as reachable. A target under a pinned footer is "in view", and a
    /// click there lands on the footer — so it is moved, whatever the setting.
    /// </summary>
    [Fact]
    public async Task Moves_a_target_that_a_pinned_footer_covers()
    {
        var (page, stage) = await ShowAsync(
            """
            <div style="height:640px">filler</div>
            <button data-testid="far" onclick="this.textContent='pressed'">press me</button>
            <div style="height:3000px">filler</div>
            <div style="position:fixed;left:0;right:0;bottom:0;height:120px;background:#222"></div>
            """);

        await new Screen(stage).PressFarAsync();

        Assert.Equal("pressed", await page.GetByTestId("far").TextContentAsync());
        Assert.True(await page.EvaluateAsync<int>("() => Math.round(window.pageYOffset)") > 0);
    }

    /// <summary>A button low on the first screen: wholly in view, nowhere near the middle.</summary>
    private const string Visible =
        """
        <div style="height:600px">filler</div>
        <button data-testid="far" onclick="this.textContent='pressed'">press me</button>
        <div style="height:3000px">filler</div>
        """;

    private const string Tall =
        """
        <div style="height:3000px">filler</div>
        <button data-testid="far" onclick="this.textContent='pressed'">press me</button>
        <input data-testid="field" />
        <div style="height:3000px">filler</div>
        """;
}

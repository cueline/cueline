namespace Cueline.Browser.Tests;

/// <summary>
/// The three ways of showing what a step touches. Each one is a claim about what ends up drawn in
/// the page, so each is asked of the page.
/// </summary>
[Collection(BrowserCollection.Name)]
public class HighlightTests(Browser browser) : BrowserTest(browser)
{
    private sealed class Screen(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task PointAsync() => PointAtAsync(Page.GetByTestId("go"));

        public Task PressAsync() => ClickAsync(Page.GetByTestId("go"));
    }

    /// <summary>
    /// A frame round the target and nothing else: the rest of the page is not darkened, which is
    /// the whole point of choosing it.
    /// </summary>
    [Fact]
    public async Task Outline_frames_the_target_and_darkens_nothing()
    {
        var (page, stage) = await ShowAsync(Button, highlight: Highlight.Outline);

        await new Screen(stage).PointAsync();

        var frame = page.Locator("#cueline-outline");
        var box = await frame.BoundingBoxAsync();
        var button = await page.GetByTestId("go").BoundingBoxAsync();

        Assert.Equal(0, await page.Locator("#cueline-spotlight").CountAsync());
        Assert.Equal("1", await frame.EvaluateAsync<string>("el => el.style.opacity"));
        Assert.InRange(box!.X, button!.X - 12, button.X);
        Assert.InRange(box.Width, button.Width, button.Width + 30);
    }

    /// <summary>
    /// A real click changes the control underneath, and a frame left standing round it reads as
    /// a late echo of the click — so the click itself puts it out.
    /// </summary>
    [Fact]
    public async Task Outline_goes_out_when_the_target_is_clicked()
    {
        var (page, stage) = await ShowAsync(Button, highlight: Highlight.Outline);

        await new Screen(stage).PressAsync();

        Assert.Equal("pressed", await page.GetByTestId("go").TextContentAsync());
        Assert.Equal("0", await page.Locator("#cueline-outline").EvaluateAsync<string>("el => el.style.opacity"));
    }

    /// <summary>Only the cursor: nothing of the look is drawn, and the click still lands.</summary>
    [Fact]
    public async Task None_draws_nothing_round_the_target()
    {
        var (page, stage) = await ShowAsync(Button, highlight: Highlight.None);

        await new Screen(stage).PressAsync();

        Assert.Equal(0, await page.Locator("#cueline-spotlight").CountAsync());
        Assert.Equal(0, await page.Locator("#cueline-outline").CountAsync());
        Assert.Equal("pressed", await page.GetByTestId("go").TextContentAsync());
    }

    private const string Button =
        """
        <button data-testid="go" style="margin:40px;width:120px" onclick="this.textContent='pressed'">go</button>
        """;
}

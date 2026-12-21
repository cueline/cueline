namespace Cueline.Browser.Tests;

/// <summary>
/// What a stretch nobody is watching actually looks like in the page. The claim is not about a flag
/// on the stage — it is that a part played off camera injects nothing, and the browser is the only
/// thing that can settle it.
/// </summary>
[Collection(BrowserCollection.Name)]
public class HurryTests(Browser browser) : BrowserTest(browser)
{
    private sealed class Screen(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task PressAsync() => ClickAsync(Page.GetByTestId("go"));
    }

    /// <summary>
    /// A spotlight lit here would be lit on something the viewer never sees — and it would land in
    /// the frame the cut lands on, so the first frame of the film would be dimmed around a button
    /// nobody was ever shown.
    /// </summary>
    [Fact]
    public async Task Lights_nothing_while_the_run_is_hurrying()
    {
        var (page, stage) = await ShowAsync(Button);
        var screen = new Screen(stage);

        using (stage.Hurry())
            await screen.PressAsync();

        Assert.Equal(0, await page.Locator("#cueline-spotlight").CountAsync());

        await screen.PressAsync();

        Assert.Equal(1, await page.Locator("#cueline-spotlight").CountAsync());
    }

    [Fact]
    public async Task Moves_at_setting_up_speed_and_goes_back_afterwards()
    {
        var (_, stage) = await ShowAsync(Button);

        Assert.Equal(Tempo.Human, stage.Tempo);

        using (stage.Hurry())
        {
            Assert.Equal(Tempo.Fast, stage.Tempo);
            Assert.Same(IPlaywrightLook.Hidden, stage.Look);
        }

        Assert.Equal(Tempo.Human, stage.Tempo);
        Assert.NotSame(IPlaywrightLook.Hidden, stage.Look);
    }

    /// <summary>
    /// The look is answered rather than stored for exactly this case: a story that changes identity
    /// does it off camera, so the page underneath the stage is replaced <b>while</b> it is hurrying.
    /// A look put back from before the hurry would be bound to a page that has been closed.
    /// </summary>
    [Fact]
    public async Task Comes_back_looking_at_the_page_the_run_is_on_now()
    {
        var (_, stage) = await ShowAsync(Button);
        var (second, _) = await ShowAsync(Button);

        var concrete = Assert.IsType<PlaywrightStage>(stage);

        using (stage.Hurry())
            concrete.MoveTo(second);

        await stage.Look.LightAsync(second.GetByTestId("go"));

        Assert.Equal(1, await second.Locator("#cueline-spotlight").CountAsync());
    }

    private const string Button =
        """<button data-testid="go" style="width:120px">Go</button>""";
}

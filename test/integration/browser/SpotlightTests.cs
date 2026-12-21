namespace Cueline.Browser.Tests;

/// <summary>
/// What is lit while something happens. Every claim here is about a stylesheet the browser has
/// resolved, so a mock could only repeat the assumption the code was written from.
/// </summary>
[Collection(BrowserCollection.Name)]
public class SpotlightTests(Browser browser) : BrowserTest(browser)
{
    private sealed class Screen(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task PressAsync() => ClickAsync(Page.GetByTestId("go"));
    }

    [Fact]
    public async Task Covers_the_page_except_the_thing_being_used()
    {
        var (page, stage) = await ShowAsync(Two);

        await new Screen(stage).PressAsync();

        var sheet = page.Locator("#cueline-spotlight");

        Assert.Equal("1", await Style(sheet, "opacity"));

        var lit = await sheet.BoundingBoxAsync();
        var button = await page.GetByTestId("go").BoundingBoxAsync();

        // The hole sits over the button with a little room around it. Tight to the edge reads as
        // a rendering fault rather than as emphasis.
        Assert.InRange(lit!.X, button!.X - 12, button.X);
        Assert.InRange(lit.Width, button.Width, button.Width + 24);
    }

    /// <summary>
    /// A sheet that swallowed clicks would break the very thing it is illustrating, and it would do
    /// it invisibly: the cursor arrives, the ring expands, nothing happens.
    /// </summary>
    [Fact]
    public async Task Does_not_swallow_the_click_it_is_illustrating()
    {
        var (page, stage) = await ShowAsync(Two);

        await new Screen(stage).PressAsync();

        Assert.Equal("pressed", await page.GetByTestId("go").TextContentAsync());
    }

    /// <summary>
    /// The light goes out when the step is over — after the beat that closes it, not when the
    /// action finished. A still picture of the step is taken in between, and a light released any
    /// earlier is caught halfway through fading.
    /// <para>
    /// Asked of the declared style rather than the computed one, because the computed one is still
    /// mid-fade the instant the step returns. The claim is that the light was let go, not that the
    /// browser has finished drawing it going.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Stays_on_until_the_step_is_over()
    {
        var (page, stage) = await ShowAsync(Two);
        var screen = new Screen(stage);
        var sheet = page.Locator("#cueline-spotlight");
        var litAfterTheAction = "0";

        await stage.PlayAsync(
        [
            Step.Do(async () =>
            {
                await screen.PressAsync();

                litAfterTheAction = await Style(sheet, "opacity");
            }),
        ]);

        Assert.Equal("1", litAfterTheAction);
        Assert.Equal("0", await sheet.EvaluateAsync<string>("el => el.style.opacity"));
    }

    /// <summary>
    /// Explaining a whole screen has to find that screen undimmed. Nothing turns the light off for
    /// a <see cref="Step.Still"/> — it is off because the step before it released its own.
    /// </summary>
    [Fact]
    public async Task Leaves_a_screen_undimmed_while_it_is_being_explained()
    {
        var (page, stage) = await ShowAsync(Two);
        var screen = new Screen(stage);

        await stage.PlayAsync([Step.Do(() => screen.PressAsync()), Step.Still()]);

        Assert.Equal("0", await Style(page.Locator("#cueline-spotlight"), "opacity"));
    }

    /// <summary>A plain test run must find nothing of Cueline's in the page at all.</summary>
    [Fact]
    public async Task Draws_nothing_when_nobody_is_watching()
    {
        var (page, stage) = await ShowAsync(Two, drawn: false);

        await new Screen(stage).PressAsync();

        Assert.Equal(0, await page.Locator("#cueline-spotlight").CountAsync());
        Assert.Equal("pressed", await page.GetByTestId("go").TextContentAsync());
    }

    private static Task<string> Style(Microsoft.Playwright.ILocator locator, string property)
        => locator.EvaluateAsync<string>($"el => getComputedStyle(el).{property}");

    private const string Two =
        """
        <!-- A fixed width, because pressing it changes its label: a light sized to the old one
             measured against the new one fails for a reason that has nothing to do with the light. -->
        <p data-testid="other">something else</p>
        <button data-testid="go" style="margin:40px;width:120px" onclick="this.textContent='pressed'">go</button>
        """;
}

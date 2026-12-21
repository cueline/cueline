namespace Cueline.Browser.Tests;

/// <summary>
/// The clapperboard, in a browser. What matters is that it covers everything and then leaves
/// nothing behind — both are facts about how a real page stacks and paints.
/// </summary>
[Collection(BrowserCollection.Name)]
public class SlateTests(Browser browser) : BrowserTest(browser)
{
    [Fact]
    public async Task Covers_the_whole_picture_while_it_is_up()
    {
        var (page, _) = await ShowAsync(Busy);

        await page.EvaluateAsync(BrowserScripts.Read(typeof(PlaywrightSession).Assembly, BrowserScripts.Slate));
        await page.EvaluateAsync("colour => window.__cuelineSlate.show(colour)", PlaywrightSlate.Color);

        var card = page.Locator("#cueline-slate");
        var box = await card.BoundingBoxAsync();

        Assert.Equal(1280, box!.Width);
        Assert.Equal(720, box.Height);

        // Whatever the application put on screen, the card paints over it. Asked of the resolved
        // style rather than by hit-testing the middle of the screen: the card deliberately takes no
        // pointer events, so nothing would ever find it that way — and what the renderer reads is
        // what was painted, not what could be clicked.
        var position = await Style(page, "position");
        var colour = await Style(page, "backgroundColor");
        var over = await page.EvaluateAsync<int>(
            "() => Number(getComputedStyle(document.getElementById('cueline-slate')).zIndex)"
            + " - Number(getComputedStyle(document.querySelector('div')).zIndex)");

        Assert.Equal("fixed", position);
        Assert.Equal("rgb(255, 0, 255)", colour);
        Assert.True(over > 0, "the card does not sit above the application");
    }

    private static Task<string> Style(Microsoft.Playwright.IPage page, string property)
        => page.EvaluateAsync<string>(
            $"() => getComputedStyle(document.getElementById('cueline-slate')).{property}");

    /// <summary>
    /// Removed rather than hidden. A card left in the page with its colour turned off is still
    /// a full-screen element over somebody else's application for the length of the film.
    /// </summary>
    [Fact]
    public async Task Leaves_nothing_behind_when_it_comes_down()
    {
        var (page, _) = await ShowAsync(Busy);

        var ended = await PlaywrightSlate.ClapAsync(page, hold: TimeSpan.Zero, () => 1234);

        Assert.Equal(1234, ended);
        Assert.Equal(0, await page.Locator("#cueline-slate").CountAsync());
    }

    /// <summary>
    /// The reading is taken after the browser has drawn, not after the style was set. The whole
    /// value of the card is that the moment is exact, and a moment that has only been requested is
    /// a moment that has not happened.
    /// </summary>
    [Fact]
    public async Task Reads_the_clock_only_once_the_card_is_really_gone()
    {
        var (page, _) = await ShowAsync(Busy);
        var gone = false;

        await PlaywrightSlate.ClapAsync(
            page,
            hold: TimeSpan.Zero,
            () =>
            {
                gone = page.Locator("#cueline-slate").CountAsync().GetAwaiter().GetResult() == 0;
                return 0;
            });

        Assert.True(gone, "the clock was read while the card was still in the page");
    }

    [Fact]
    public async Task Does_not_put_up_a_second_card_when_asked_twice()
    {
        var (page, _) = await ShowAsync(Busy);

        await page.EvaluateAsync(BrowserScripts.Read(typeof(PlaywrightSession).Assembly, BrowserScripts.Slate));
        await page.EvaluateAsync("colour => window.__cuelineSlate.show(colour)", PlaywrightSlate.Color);
        await page.EvaluateAsync("colour => window.__cuelineSlate.show(colour)", PlaywrightSlate.Color);

        Assert.Equal(1, await page.Locator("#cueline-slate").CountAsync());
    }

    private const string Busy =
        """
        <div style="position:fixed;inset:0;background:#123;z-index:2147483000">an application</div>
        """;
}

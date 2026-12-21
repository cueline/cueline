namespace Cueline.Browser.Tests;

/// <summary>
/// A click that takes the browser to another page tears down the document the cursor is drawn in,
/// and the drawing does not get a say in when that happens.
/// </summary>
[Collection(BrowserCollection.Name)]
public class NavigationTests(Browser browser) : BrowserTest(browser)
{
    private sealed class Screen(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task PressAsync() => ClickAsync(Page.GetByTestId("go"));
    }

    /// <summary>
    /// A "Sign in" button that sends the browser to a login page failed the whole recording: the
    /// cursor was still being animated in the page being left, and the browser threw away the
    /// document under it. The slow response is what makes the race certain rather than likely —
    /// the second click starts on the old page and the new one arrives while the cursor travels.
    /// </summary>
    [Fact]
    public async Task Keeps_drawing_across_a_navigation()
    {
        var (page, stage) = await ShowAsync(string.Empty);

        await page.RouteAsync($"{Origin}/**", async route =>
        {
            var next = route.Request.Url.EndsWith("/next", StringComparison.Ordinal);

            if (next)
                await Task.Delay(150);

            await route.FulfillAsync(new() { ContentType = "text/html", Body = next ? Next : First });
        });

        await page.GotoAsync($"{Origin}/first");

        var screen = new Screen(stage);

        await screen.PressAsync();
        await screen.PressAsync();

        Assert.EndsWith("/next", page.Url, StringComparison.Ordinal);
        Assert.Equal("pressed", await page.GetByTestId("go").TextContentAsync());
    }

    private const string Origin = "http://cueline.test";

    private const string First =
        """
        <body style="margin:0"><a data-testid="go" href="/next" style="display:block;margin:40px;width:120px">go</a></body>
        """;

    private const string Next =
        """
        <body style="margin:0"><button data-testid="go" style="display:block;margin:40px;width:120px" onclick="this.textContent='pressed'">go</button></body>
        """;
}

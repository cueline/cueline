namespace Cueline.Browser.Tests;

/// <summary>
/// A click lands on a point on the screen, and a point does not wait for anything. These are the
/// cases where the thing being clicked is there but cannot take the click yet.
/// </summary>
[Collection(BrowserCollection.Name)]
public class ClickTests(Browser browser) : BrowserTest(browser)
{
    private sealed class Screen(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task PressAsync() => ClickAsync(Page.GetByTestId("go"));
    }

    /// <summary>
    /// An application that covers the screen for a moment after every navigation — a "please wait"
    /// layer — took the click on that layer: the step ended, and nothing had happened.
    /// </summary>
    [Fact]
    public async Task Waits_for_a_layer_over_the_button_to_go()
    {
        var (page, stage) = await ShowAsync(Covered, drawn: false);

        await new Screen(stage).PressAsync();

        Assert.Equal("pressed", await page.GetByTestId("go").TextContentAsync());
    }

    private const string Covered =
        """
        <button data-testid="go" style="margin:40px;width:120px" onclick="this.textContent='pressed'">go</button>
        <div id="wait" style="position:fixed;inset:0;background:rgba(0,0,0,.3)">Processing...</div>
        <script>setTimeout(() => document.getElementById('wait').remove(), 400);</script>
        """;
}

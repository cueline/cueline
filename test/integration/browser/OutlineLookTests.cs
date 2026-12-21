using Cueline.Selenium;

using OpenQA.Selenium;

namespace Cueline.Browser.Tests;

/// <summary>
/// <c>look.outline</c> in a real page: the frame the outline highlight draws takes the project's colour,
/// width and timing, and stays as it always was when the project says nothing.
/// </summary>
[Collection(BrowserCollection.Name)]
public class OutlineLookTests(Browser browser) : BrowserTest(browser)
{
    private sealed class Screen(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task PointAsync() => PointAtAsync(Page.GetByTestId("go"));
    }

    /// <summary>
    /// Why: a project that says nothing in "look.outline" must get the frame it always had — three
    /// pixels of the same red — or every film made with the outline highlight would change on upgrade.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Without_look_outline_the_frame_is_the_one_it_always_was()
    {
        var (page, stage) = await ShowAsync(Button, highlight: Highlight.Outline);

        await new Screen(stage).PointAsync();

        var frame = page.Locator("#cueline-outline");

        Assert.Equal("3px", await frame.EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));
        Assert.Equal("rgba(255, 59, 48, 0.95)", await frame.EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));
        Assert.Equal("1", await frame.EvaluateAsync<string>("el => el.style.opacity"));
    }

    /// <summary>
    /// Why: the colour, width, hold and fade the project writes are what the page draws — a frame in the
    /// project's colour and width, gone as soon as a zero hold and fade say.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_frame_takes_the_projects_colour_width_and_timing()
    {
        var (page, _) = await ShowAsync(Button, highlight: Highlight.Outline);
        var stage = new PlaywrightStage(
            page, Tempo.Human, drawn: true, Highlight.Outline, Scroll.WhenNeeded, click: null,
            new OutlineLook(0x0A, 0x84, 0xFF, 5, Hold: TimeSpan.Zero, Fade: TimeSpan.Zero));

        await new Screen(stage).PointAsync();

        var frame = page.Locator("#cueline-outline");

        Assert.Equal("5px", await frame.EvaluateAsync<string>("el => getComputedStyle(el).borderTopWidth"));
        Assert.Equal("rgba(10, 132, 255, 0.95)", await frame.EvaluateAsync<string>("el => getComputedStyle(el).borderTopColor"));

        await page.WaitForFunctionAsync("() => document.getElementById('cueline-outline').style.opacity === '0'");
    }

    /// <summary>
    /// Why: Selenium draws with the same look.js, so it has to hand it the same frame — the project's
    /// colour and width — or a story played on Selenium would be framed differently from its twin.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Selenium_draws_the_projects_frame_too()
    {
        await using var session = await SeleniumSession.StartAsync(new SeleniumOptions
        {
            Width = 1280,
            Height = 720,
            Url = "data:text/html," + Uri.EscapeDataString($"<body style=\"margin:0\">{Button}</body>"),
        });

        // A run that films nothing draws nothing, so the stage is asked to draw, as the Playwright twin does.
        var stage = new SeleniumStage(
            session.Driver,
            Tempo.Human with { CursorTravel = TimeSpan.FromMilliseconds(60), ScrollDuration = TimeSpan.FromMilliseconds(60), PauseAfterStep = TimeSpan.FromMilliseconds(20), TypingDelay = TimeSpan.Zero },
            drawn: true,
            Highlight.Outline,
            Scroll.WhenNeeded,
            click: null,
            new OutlineLook(0x0A, 0x84, 0xFF, 6, Hold: TimeSpan.FromMilliseconds(5000), Fade: TimeSpan.FromMilliseconds(380)));

        await stage.Look.LightAsync(session.Driver.FindElement(By.CssSelector("[data-testid=go]")));

        var frame = session.Driver.FindElement(By.Id("cueline-outline"));

        Assert.Equal("6px", frame.GetCssValue("border-top-width"));
        Assert.Equal("rgba(10, 132, 255, 0.95)", frame.GetCssValue("border-top-color"));
    }

    private const string Button =
        """
        <button data-testid="go" style="margin:40px;width:120px">go</button>
        """;
}

using Cueline.Selenium;

using OpenQA.Selenium;

namespace Cueline.Browser.Tests;

/// <summary>
/// The helpers a page object is written with — click, type, point, light, wait — on the form of the
/// reference site (<c>test/site</c>), in Playwright and in Selenium. The same page object methods are
/// what every story's steps call, so they have to act on the page as their names say.
/// </summary>
[Collection(BrowserCollection.Name)]
public sealed class PageObjectTests(Browser browser)
{
    private sealed class PlaywrightForm(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public async Task SuggestAsync(string place)
        {
            await TypeAsync(Page.Locator("#place"), place);
            await ClickAsync(Page.Locator("#notify"));
            await PointAtAsync(Page.Locator("#kind"));
            await LightAsync(Page.Locator("#secrets"));
            await ExpectHiddenAsync(Page.Locator("#sent"));
            await ClickAsync(Page.Locator("#send"));
            await ExpectVisibleAsync(Page.Locator("#sent"));
        }
    }

    private sealed class SeleniumForm(ISeleniumStage stage) : SeleniumPageObject(stage)
    {
        public async Task SuggestAsync(string place)
        {
            await TypeAsync(By.Id("place"), place);
            await TypeAsync(Find(By.Id("note")), "Fog on two days out of three.");
            await ClickAsync(Find(By.Id("notify")));
            await PointAtAsync(By.Id("kind"));
            await PointAtAsync(Find(By.Id("place")));
            await LightAsync(By.Id("secrets"));
            await LightAsync(Find(By.Id("secrets")));
            await ExpectHiddenAsync(By.Id("sent"));
            await ClickAsync(By.Id("send"));
            await ExpectVisibleAsync(By.Id("sent"));
        }

        public string Url => Driver.Url;
    }

    /// <summary>
    /// Why: a Playwright page object types, clicks, points, lights and waits through the camera; on the
    /// form, the suggestion is typed, the box ticked, and sending it shows the thank-you note.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_playwright_page_object_fills_and_sends_the_form()
    {
        var context = await browser.Instance.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } });
        var page = await context.NewPageAsync();

        await page.GotoAsync(Address("en", "contribute.html"));
        await new PlaywrightForm(new PlaywrightStage(page, Tempo.Fast, drawn: true, Highlight.Outline, Scroll.WhenNeeded)).SuggestAsync("Hollow Bay");

        Assert.Contains("place=Hollow+Bay", page.Url, StringComparison.Ordinal);
        Assert.Contains("notify=yes", page.Url, StringComparison.Ordinal);
        Assert.EndsWith("#sent", page.Url, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the Selenium page object has the same helpers, each taking a By or an element already
    /// found; on the same form they have to leave the same result as the Playwright twin.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    [Trait("Category", "LocalOnly")]
    public async Task A_selenium_page_object_fills_and_sends_the_form()
    {
        await using var session = await SeleniumSession.StartAsync(new SeleniumOptions
        {
            Width = 1280,
            Height = 800,
            Url = Address("pl", "contribute.html"),
            Tempo = Tempo.Fast,
        });

        var form = new SeleniumForm(session.Stage);

        await form.SuggestAsync("Pusta Zatoka");

        Assert.Contains("notify=yes", form.Url, StringComparison.Ordinal);
        Assert.EndsWith("#sent", form.Url, StringComparison.Ordinal);
    }

    private static string Address(string language, string page)
        => new Uri(Path.Combine(AppContext.BaseDirectory, "site", language, page)).AbsoluteUri;
}

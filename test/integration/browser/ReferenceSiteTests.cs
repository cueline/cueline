using Microsoft.Playwright;

namespace Cueline.Browser.Tests;

/// <summary>
/// The reference site in <c>test/site</c>, in a real browser: what the stories and frozen cases are
/// recorded on has to load cleanly, search, and survive a camera click on a link that opens another
/// page as fast as a local file does.
/// </summary>
[Collection(BrowserCollection.Name)]
public sealed class ReferenceSiteTests(Browser browser)
{
    private static readonly string[] Pages = ["index.html", "search.html", "lumenport.html", "ashby-vale.html", "contribute.html"];

    private sealed class Atlas(IPlaywrightStage stage) : PlaywrightPageObject(stage)
    {
        public Task OpenAsync(string name) => ClickAsync(Page.Locator("#results a.result").Filter(new() { HasText = name, Visible = true }));

        public Task OpenSectionAsync(string section) => ClickAsync(Page.Locator($"[id='toc-{section}'] > a"));
    }

    /// <summary>
    /// Why: a page that logs an error, or asks for anything that is not one of its own files, would be
    /// recorded differently on a machine without the network, or by the next browser. Every page in
    /// both languages loads with no error in the console and no request leaving the site.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Every_page_loads_with_nothing_from_outside_and_no_error()
    {
        var page = await NewPageAsync();
        var problems = new List<string>();

        page.Console += (_, message) =>
        {
            if (message.Type == "error")
                problems.Add($"console: {message.Text}");
        };
        page.Request += (_, request) =>
        {
            if (!request.Url.StartsWith("file:", StringComparison.Ordinal))
                problems.Add($"request: {request.Url}");
        };
        page.RequestFailed += (_, request) => problems.Add($"failed: {request.Url}");

        foreach (var language in new[] { "en", "pl" })
        {
            foreach (var name in Pages)
            {
                await page.GotoAsync(Address(language, name));
                await page.WaitForLoadStateAsync(LoadState.Load);
            }
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    /// <summary>
    /// Why: the stories look an entry up by typing into the search box and pressing Enter, from a file.
    /// The results page keeps only the entries matching every word, in the page's own language, and says
    /// so; a word nothing matches shows the empty state.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_search_keeps_only_what_matches_from_a_file()
    {
        var page = await NewPageAsync();

        await page.GotoAsync(Address("pl", "index.html"));
        await page.Locator("#q").FillAsync("Dolina Ashby");
        await page.Locator("#q").PressAsync("Enter");
        await page.WaitForURLAsync("**/search.html?q=*");

        Assert.Equal(["Dolina Ashby"], await page.Locator("#results > li:not([hidden]) a.result").AllInnerTextsAsync());
        Assert.Equal("Wyniki dla „Dolina Ashby”: 1", await page.Locator("#summary").InnerTextAsync());
        Assert.False(await page.Locator("#empty").IsVisibleAsync());

        await page.GotoAsync(Address("en", "search.html") + "?q=nowhere");

        Assert.Empty(await page.Locator("#results > li:not([hidden])").AllAsync());
        Assert.True(await page.Locator("#empty").IsVisibleAsync());
    }

    /// <summary>
    /// Why: a link to a local page navigates before the cursor has been released in the page being
    /// left, every time — the race a slow server only makes likely. A camera click on a search result
    /// opens the entry, and a click in the contents lands on its section, while Cueline draws.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_camera_click_on_a_local_link_opens_the_page_while_drawing()
    {
        var page = await NewPageAsync();
        var atlas = new Atlas(new PlaywrightStage(page, Tempo.Fast, drawn: true, Highlight.Outline, Scroll.WhenNeeded));

        await page.GotoAsync(Address("en", "search.html") + "?q=Lumenport");
        await atlas.OpenAsync("Lumenport");
        await page.Locator("#title").WaitForAsync();

        Assert.EndsWith("/en/lumenport.html", page.Url, StringComparison.Ordinal);

        await atlas.OpenSectionAsync("Harbour");

        Assert.EndsWith("#Harbour", page.Url, StringComparison.Ordinal);
        Assert.True(await page.Locator("#Harbour").IsVisibleAsync());
    }

    private static string Address(string language, string page)
        => new Uri(Path.Combine(AppContext.BaseDirectory, "site", language, page)).AbsoluteUri;

    private async Task<IPage> NewPageAsync()
    {
        var context = await browser.Instance.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } });

        return await context.NewPageAsync();
    }
}

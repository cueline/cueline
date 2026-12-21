using Microsoft.Playwright;

namespace Cueline.Browser.Tests;

/// <summary>
/// One browser for the whole suite. Launching Chromium costs a second or two and nothing here
/// changes it — each test gets its own context, which is what actually has to be clean.
/// </summary>
public sealed class Browser : IAsyncLifetime
{
    private IPlaywright playwright = null!;

    internal IBrowser Instance { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Instance = await playwright.Chromium.LaunchAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Instance.CloseAsync();

        playwright.Dispose();
    }
}

[CollectionDefinition(Name)]
public sealed class BrowserCollection : ICollectionFixture<Browser>
{
    internal const string Name = "browser";
}

/// <summary>A page with something on it, and the stage that plays on it.</summary>
public abstract class BrowserTest(Browser browser)
{
    /// <summary>
    /// Opens a page showing the given body.
    /// </summary>
    /// <param name="body">The markup to show.</param>
    /// <param name="drawn">
    /// Whether Cueline draws into the page. False is what a plain test run looks like, and the
    /// distinction matters: correctness must not depend on anybody watching.
    /// </param>
    /// <param name="highlight">How the target of each step is shown.</param>
    /// <param name="scroll">When the page travels to the target.</param>
    protected async Task<(IPage Page, IPlaywrightStage Stage)> ShowAsync(
        string body, bool drawn = true, Highlight highlight = Highlight.Dim, Scroll scroll = Scroll.WhenNeeded)
    {
        var context = await browser.Instance.NewContextAsync(new()
        {
            ViewportSize = new() { Width = 1280, Height = 720 },
        });

        var page = await context.NewPageAsync();

        await page.SetContentAsync($"<body style=\"margin:0\">{body}</body>");

        return (page, new PlaywrightStage(page, drawn ? Tempo.Human : Tempo.Fast, drawn, highlight, scroll));
    }
}

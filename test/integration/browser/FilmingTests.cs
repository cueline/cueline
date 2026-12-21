using Microsoft.Playwright;

namespace Cueline.Browser.Tests;

/// <summary>
/// Telling the application it is on camera, and letting a project say anything else the page needs
/// to know before it loads. Both are init scripts, and what matters about an init script is when it
/// runs — which only a browser can settle.
/// </summary>
[Collection(BrowserCollection.Name)]
public class FilmingTests(Browser browser)
{
    /// <summary>
    /// A stylesheet has to be able to hide something with no code at all, so the notice is an
    /// attribute on the document rather than only a variable.
    /// </summary>
    [Fact]
    public async Task Tells_the_application_it_is_being_filmed()
    {
        var page = await OnCameraAsync();

        Assert.True(await page.EvaluateAsync<bool>("() => window.cuelineRecording === true"));
        Assert.True(await page.EvaluateAsync<bool>(
            "() => document.documentElement.hasAttribute('data-cueline-recording')"));
    }

    /// <summary>
    /// The notice has to hold from the first frame, so a badge the application hides is never in
    /// the film at all. Told after the page had loaded, it would be there for a moment and gone —
    /// which is worse than leaving it, because now it flickers.
    /// </summary>
    [Fact]
    public async Task Hides_what_the_application_hides_from_the_very_first_frame()
    {
        var page = await OnCameraAsync(
            """
            <style>html[data-cueline-recording] .badge { display: none }</style>
            <div class="badge">staging</div>
            """);

        Assert.False(await page.GetByText("staging").IsVisibleAsync());
    }

    /// <summary>
    /// A run nobody is recording is told nothing. The more an ordinary test run looks like ordinary
    /// use of the application, the more it is worth as a test.
    /// </summary>
    [Fact]
    public async Task Says_nothing_to_an_application_nobody_is_recording()
    {
        var page = await OnCameraAsync(filmed: false);

        Assert.False(await page.EvaluateAsync<bool>("() => window.cuelineRecording === true"));
        Assert.False(await page.EvaluateAsync<bool>(
            "() => document.documentElement.hasAttribute('data-cueline-recording')"));
    }

    /// <summary>
    /// The project's own script runs after Cueline's, so it can see that it is being filmed and act
    /// on it. The other way round it would be deciding without knowing.
    /// </summary>
    [Fact]
    public async Task Runs_the_project_script_where_it_can_see_the_camera()
    {
        var page = await OnCameraAsync(script: "window.sawTheCamera = window.cuelineRecording === true;");

        Assert.True(await page.EvaluateAsync<bool>("() => window.sawTheCamera === true"));
    }

    /// <summary>
    /// And it holds across a navigation, which is the whole reason it is an init script: a value
    /// set once on a blank page is gone the moment the story goes anywhere.
    /// </summary>
    [Fact]
    public async Task Keeps_both_across_a_navigation()
    {
        var page = await OnCameraAsync(script: "window.chosenLanguage = 'pl';");

        await page.GotoAsync("data:text/html,<p>somewhere else</p>");

        Assert.True(await page.EvaluateAsync<bool>("() => window.cuelineRecording === true"));
        Assert.Equal("pl", await page.EvaluateAsync<string>("() => window.chosenLanguage"));
    }

    /// <summary>
    /// A fresh page is on about:blank, where the browser refuses localStorage — the very thing a
    /// project script usually sets. Run there at once, the script threw and the browser never opened.
    /// </summary>
    [Fact]
    public async Task Opens_with_a_script_the_blank_page_would_refuse()
    {
        var context = await browser.Instance.NewContextAsync();
        var page = await context.NewPageAsync();

        await Filming.PrepareAsync(page, filmed: false, "localStorage.setItem('culture', 'pl');");

        Assert.Equal("about:blank", page.Url);
    }

    private async Task<IPage> OnCameraAsync(string body = "<p>an application</p>", bool filmed = true, string? script = null)
    {
        var context = await browser.Instance.NewContextAsync(new()
        {
            ViewportSize = new() { Width = 800, Height = 600 },
        });

        var page = await context.NewPageAsync();

        await Filming.PrepareAsync(page, filmed, script);

        // Navigated rather than SetContent, because SetContent does not count as a navigation for
        // an init script and the test would be measuring the direct evaluation instead.
        await page.GotoAsync($"data:text/html,{Uri.EscapeDataString(body)}");

        return page;
    }
}

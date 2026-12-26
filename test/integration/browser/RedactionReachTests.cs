using Cueline.Artifacts;

using Microsoft.Playwright;

namespace Cueline.Browser.Tests;

/// <summary>
/// How far covering reaches in a live page: into shadow roots and frames, and what happens to a
/// selector the page cannot read.
/// </summary>
[Collection(BrowserCollection.Name)]
public class RedactionReachTests(Browser browser) : BrowserTest(browser)
{
    private const string Secret =
        "<p id=\"secret\" style=\"position:absolute;left:100px;top:100px;margin:0;font:40px monospace;background:#fff;color:#000\">alice@example.com</p>";

    private static readonly (int R, int G, int B) Red = (255, 0, 0);

    /// <summary>
    /// Why: web components draw their data in shadow roots; an element the story names there, by
    /// selector, pattern or locator, must be covered like any other.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("selector")]
    [InlineData("pattern")]
    [InlineData("locator")]
    public async Task Covers_an_element_inside_an_open_shadow_root(string by)
    {
        var (page, stage) = await ShowAsync("<div id=\"host\"></div>");

        await page.EvaluateAsync(
            "html => { document.getElementById('host').attachShadow({ mode: 'open' }).innerHTML = html; }", Secret);

        var covering = new PlaywrightStage(page, Tempo.Human, true, Highlight.Dim, Scroll.WhenNeeded);
        await covering.StartRedactionAsync(new RedactLook(RedactLook.Box, "#ff0000", [], [], []));

        var redaction = by switch
        {
            "selector" => Redaction.Selector("#secret"),
            "pattern" => Redaction.Text("email"),
            _ => Redaction.Element(() => page.Locator("#secret")),
        };

        await covering.RedactAsync([redaction]);
        await NextFrameAsync(page);

        Assert.Equal(Red, await CentreAsync(page, page.Locator("#secret")));

        await covering.PauseRedactionAsync();
    }

    /// <summary>
    /// Why: a payment form in a frame is usually loaded before the step that asks to cover it, so a
    /// cover added by a step must reach the frames already on the page.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_in_a_frame_already_loaded_what_a_step_adds()
    {
        var (page, stage) = await ShowAsync("<p>nothing yet</p>");

        await page.RouteAsync("http://atlas.test/**", route => route.FulfillAsync(new()
        {
            ContentType = "text/html",
            Body = route.Request.Url.EndsWith("/form", StringComparison.Ordinal)
                ? "<body style=\"margin:0\">" + Secret +
                  "<p id=\"account\" style=\"position:absolute;left:100px;top:200px;margin:0;font:40px monospace\">12345678</p></body>"
                : "<body style=\"margin:0\"><iframe src=\"/form\" style=\"border:0;width:800px;height:400px\"></iframe></body>",
        }));

        await ((PlaywrightStage)stage).StartRedactionAsync(new RedactLook(RedactLook.Box, "#ff0000", ["#account"], [], []));
        await page.GotoAsync("http://atlas.test/");

        var frame = page.FrameLocator("iframe");
        await frame.Locator("#secret").WaitForAsync();
        await NextFrameAsync(page);

        // The project's own cover is in place in the frame.
        Assert.Equal(Red, await CentreAsync(page, frame.Locator("#account")));

        await stage.RedactAsync([Redaction.Selector("#secret")]);
        await NextFrameAsync(page);

        Assert.Equal(Red, await CentreAsync(page, frame.Locator("#secret")));
    }

    /// <summary>
    /// Why: a selector the page cannot read covers nothing; while other covers are drawn nobody would
    /// notice, so it is recorded with the step that named it, and the recording goes on.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Records_a_step_s_unreadable_selector_and_covers_the_rest()
    {
        var (page, stage) = await ShowAsync(Secret);
        var covering = (PlaywrightStage)stage;
        await covering.StartRedactionAsync(new RedactLook(RedactLook.Box, "#ff0000", [], [], []));
        RedactionOrigin.Step = "step 2";

        await stage.RedactAsync([Redaction.Selector("#secret"), Redaction.Selector("p[[")]);
        await NextFrameAsync(page);

        Assert.Equal([new UnreadSelector("p[[", "step 2")], covering.UnreadSelectors);
        Assert.Equal(Red, await CentreAsync(page, page.Locator("#secret")));

        await covering.PauseRedactionAsync();
    }

    /// <summary>
    /// Why: the same for a selector in <c>look.redact</c>.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Records_a_project_s_unreadable_selector_and_covers_the_rest()
    {
        var (page, stage) = await ShowAsync(Secret);
        var covering = (PlaywrightStage)stage;

        await covering.StartRedactionAsync(new RedactLook(RedactLook.Box, "#ff0000", ["#secret", "p[["], [], []));
        await NextFrameAsync(page);

        Assert.Equal([new UnreadSelector("p[[", RedactionOrigin.Project)], covering.UnreadSelectors);
        Assert.Equal(Red, await CentreAsync(page, page.Locator("#secret")));

        await covering.PauseRedactionAsync();
    }

    /// <summary>
    /// Why: a frame may leave the page while the covers are being put into the frames.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_frame_that_goes_away_while_being_covered_does_not_fail_the_step()
    {
        var (page, stage) = await ShowAsync(
            "<iframe srcdoc=\"<p>a</p>\"></iframe><iframe id=\"b\" srcdoc=\"<p>b</p>\"></iframe><iframe srcdoc=\"<p>c</p>\"></iframe>");
        // Loaded first: an observer put into the empty document before it would be lost with it.
        await page.FrameLocator("iframe >> nth=0").Locator("p").WaitForAsync();
        var first = (await (await page.QuerySelectorAsync("iframe"))!.ContentFrameAsync())!;

        // The first frame removes the second the moment anything is drawn into it.
        await first.EvaluateAsync(
            "() => new MutationObserver(() => parent.document.getElementById('b')?.remove())" +
            ".observe(document.documentElement, { childList: true, subtree: true, attributes: true })");

        await stage.RedactAsync([Redaction.Selector("p")]);

        await page.Locator("#b").WaitForAsync(new() { State = Microsoft.Playwright.WaitForSelectorState.Detached });
    }

    /// <summary>
    /// Why: a refused pattern stops the step, and the picture of that step must still be covered.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_picture_of_a_step_with_a_refused_pattern_still_has_its_covers()
    {
        var frames = Path.Combine(Path.GetTempPath(), "cueline-failure-" + Guid.NewGuid().ToString("N"));
        await using var session = await PlaywrightSession.StartAsync(new PlaywrightOptions
        {
            Width = 1280,
            Height = 720,
            Url = "data:text/html," + Uri.EscapeDataString("<body style=\"margin:0\">" + Secret),
            Redact = new RedactLook(RedactLook.Box, "#ff0000", [], [], []),
            FramesFolder = frames,
            Tempo = StoryRunCore.FramesTempo,
        });
        var path = frames + ".png";

        try
        {
            await session.PlayAsync([Step.Still().Cue("en", "Look.")]);
            await Assert.ThrowsAnyAsync<Exception>(() => session.Stage.RedactAsync(
                [Redaction.Element(() => session.Page.Locator("#secret")), Redaction.Text("(?>nothing)")]));
            await ((IStorySession<IPlaywrightStage>)session).PhotographAsync(path);

            var box = (await session.Page.Locator("#secret").BoundingBoxAsync())!;
            var png = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);

            Assert.Equal(Red, await RedactionTests.PixelAsync(session.Page, png, (int)box.X + 3, (int)box.Y + 3));
        }
        finally
        {
            File.Delete(path);

            if (Directory.Exists(frames))
                Directory.Delete(frames, recursive: true);
        }
    }

    /// <summary>
    /// Why: no script runs in a frame sandboxed without scripts, so only a cover over the whole frame, from its first frame, hides what it shows.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("sandbox")]
    [InlineData("sandbox=\"allow-same-origin\"")]
    public async Task Covers_a_frame_sandboxed_without_scripts_whole_from_the_first_frame_and_warns(string sandbox)
    {
        var (page, stage) = await ShowAsync("<p>nothing yet</p>");
        var covering = (PlaywrightStage)stage;

        await page.RouteAsync("http://atlas.test/**", route => route.FulfillAsync(new()
        {
            ContentType = "text/html",
            Body = route.Request.Url.Contains("/ad", StringComparison.Ordinal)
                ? "<body style=\"margin:0\">" + Secret + "</body>"
                : $"<body style=\"margin:0\"><iframe src=\"/ad?key=1\" {sandbox} style=\"border:0;width:800px;height:400px\"></iframe>" +
                  "<script>requestAnimationFrame(() => { const c = document.querySelector('#cueline-redact > div');" +
                  " window.firstCovered = !!c && c.style.display !== 'none'; });</script></body>",
        }));

        await covering.StartRedactionAsync(new RedactLook(RedactLook.Box, "#ff0000", [], ["email"], []));
        await page.GotoAsync("http://atlas.test/");
        await page.FrameLocator("iframe").Locator("#secret").WaitForAsync();
        await NextFrameAsync(page);

        Assert.True(await page.EvaluateAsync<bool>("() => window.firstCovered"));
        Assert.Equal(Red, await CentreAsync(page, page.FrameLocator("iframe").Locator("#secret")));
        Assert.Equal(Red, await CentreAsync(page, page.Locator("iframe")));

        for (var i = 0; i < 100 && covering.RedactionWarnings.Count == 0; i++)
            await Task.Delay(50, TestContext.Current.CancellationToken);

        var warning = Assert.Single(covering.RedactionWarnings);
        Assert.StartsWith("the frame iframe[src=\"http://atlas.test/ad\"] on / is sandboxed without \"allow-scripts\"", warning, StringComparison.Ordinal);

        await covering.PauseRedactionAsync();
    }

    /// <summary>
    /// Why: an address shown as a hint or as the chosen option of a list is as readable as one in the text.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("<input id=\"field\" placeholder=\"alice@example.com\">")]
    [InlineData("<select id=\"field\"><option>nobody</option><option selected>alice@example.com</option></select>")]
    [InlineData("<select id=\"field\" size=\"3\"><option>nobody</option><option>alice@example.com</option></select>")]
    public async Task Covers_a_field_that_shows_an_address(string field)
    {
        var (page, stage) = await ShowAsync("<div style=\"position:absolute;left:100px;top:100px\">" + field + "</div>");
        var covering = (PlaywrightStage)stage;

        await covering.StartRedactionAsync(new RedactLook(RedactLook.Box, "#ff0000", [], ["email"], []));
        await NextFrameAsync(page);

        Assert.Equal(Red, await CentreAsync(page, page.Locator("#field")));

        await covering.PauseRedactionAsync();
    }

    private static async Task<(int R, int G, int B)> CentreAsync(IPage page, ILocator element)
    {
        var box = (await element.BoundingBoxAsync())!;
        var png = await page.ScreenshotAsync();

        // Near the left edge of the line, above the middle: inside the cover, whatever the glyphs.
        return await RedactionTests.PixelAsync(page, png, (int)(box.X + 3), (int)(box.Y + 3));
    }

    private static Task NextFrameAsync(IPage page)
        => page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r())))");
}

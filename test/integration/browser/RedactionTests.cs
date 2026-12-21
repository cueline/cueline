using Microsoft.Playwright;

namespace Cueline.Browser.Tests;

/// <summary>
/// Covering data in a live page, before anything is recorded or photographed.
/// </summary>
[Collection(BrowserCollection.Name)]
public class RedactionTests(Browser browser) : BrowserTest(browser)
{
    private const string Secret =
        "<p id=\"secret\" style=\"position:absolute;left:100px;top:100px;margin:0;font:40px sans-serif;background:#fff;color:#000\">alice@example.com</p>";

    private static readonly RedactLook Red = new(RedactLook.Box, "#ff0000", ["#secret"], [], []);

    /// <summary>
    /// Why: the raw pixels must never leave the browser — a screenshot, which is what the guide's stills
    /// and the insets are made of, shows the cover where the data was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_a_selector_s_element_in_a_screenshot_of_the_page()
    {
        var (page, stage) = await ShowAsync(Secret);

        await ((PlaywrightStage)stage).StartRedactionAsync(Red);
        await stage.RefreshRedactionAsync();

        var png = await page.ScreenshotAsync();
        var box = (await page.Locator("#secret").BoundingBoxAsync())!;

        Assert.Equal((255, 0, 0), await PixelAsync(page, png, (int)(box.X + (box.Width / 2)), (int)(box.Y + (box.Height / 2))));
        Assert.Equal((255, 255, 255), await PixelAsync(page, png, 20, 20));
    }

    /// <summary>
    /// Why: a text pattern covers every match in the page's text and every field whose value matches —
    /// including one typed after the page loaded, in the next frame — and each place counts once in
    /// the render report.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_text_and_fields_that_match_a_pattern_and_counts_each_place_once()
    {
        var (page, stage) = await ShowAsync(
            "<p id=\"t\">Write to bob@example.com any time.</p><input id=\"a\" value=\"carol@example.org\"><input id=\"b\">");

        await ((PlaywrightStage)stage).StartRedactionAsync(new RedactLook(RedactLook.Box, "#000000", [], ["email"], []));
        await stage.RefreshRedactionAsync();

        Assert.Equal(2, await CoversAsync(page));

        await page.Locator("#b").FillAsync("dave@example.net");
        await NextFrameAsync(page);

        Assert.Equal(3, await CoversAsync(page));

        await page.Locator("#b").FillAsync("nothing to hide");
        await NextFrameAsync(page);

        Assert.Equal(2, await CoversAsync(page));
        await WaitForAsync(() => ((PlaywrightStage)stage).RedactedPlaces == 3);
    }

    /// <summary>
    /// Why: ".Redact(() => element)" covers what a locator finds, and keeps covering it when the
    /// application draws the element anew — it is found again while the story plays.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_a_locator_s_element_and_finds_it_again_when_it_is_drawn_anew()
    {
        var (page, stage) = await ShowAsync("<div id=\"box\"><span id=\"name\">Anna Nowak</span></div>");

        await stage.RedactAsync([Redaction.Element(() => page.Locator("#name"))]);

        Assert.Equal(1, await CoversAsync(page));

        await page.EvaluateAsync("() => document.getElementById('box').innerHTML = '<span id=\"name\">Anna Nowak</span>'");
        await WaitForAsync(async () => await CoversAsync(page) == 1);

        await ((PlaywrightStage)stage).PauseRedactionAsync();
    }

    /// <summary>
    /// Why: covering is for a run somebody watches; a plain test run injects nothing into the
    /// application, covers included.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Injects_nothing_on_a_run_nobody_watches()
    {
        var (page, stage) = await ShowAsync(Secret, drawn: false);

        await ((PlaywrightStage)stage).StartRedactionAsync(Red);
        await stage.RedactAsync([Redaction.Selector("#secret")]);

        Assert.False(await page.EvaluateAsync<bool>("() => !!window.__cuelineRedact"));
        Assert.Null(((PlaywrightStage)stage).RedactedPlaces);
    }

    /// <summary>
    /// Why: what the project covers is covered from the first frame of every page the story opens — the
    /// covering script runs before the page's own on every navigation.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Keeps_covering_after_the_page_navigates()
    {
        var (page, stage) = await ShowAsync("<p>nothing yet</p>");

        await ((PlaywrightStage)stage).StartRedactionAsync(Red with { Style = RedactLook.Blur });
        await page.GotoAsync("data:text/html," + Uri.EscapeDataString($"<body style=\"margin:0\">{Secret}</body>"));
        await NextFrameAsync(page);

        Assert.Equal(1, await CoversAsync(page));
        Assert.Contains("blur(", await page.EvaluateAsync<string>("() => document.querySelector('#cueline-redact > div').style.cssText"));
    }

    /// <summary>
    /// Why: covering follows where the picture goes, not the cursor's tempo — a story filmed at
    /// setting-up speed draws no cursor and must still be covered.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_on_a_recorded_run_that_draws_no_cursor()
    {
        var (page, stage) = await ShowAsync(Secret, drawn: false);

        ((PlaywrightStage)stage).Covering = true;

        await stage.RedactAsync([Redaction.Selector("#secret")]);

        Assert.Equal(1, await CoversAsync(page));
    }

    /// <summary>
    /// Why: .NET checks a pattern when the story is read, but the page is what matches it; a pattern
    /// JavaScript cannot read would cover nothing without a word, so it stops the run instead.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Refuses_a_pattern_the_page_cannot_read()
    {
        var (_, stage) = await ShowAsync(Secret);

        var refused = await Assert.ThrowsAsync<CuelineException>(() => stage.RedactAsync([Redaction.Text("(?i)alice")]));

        Assert.Contains("(?i)alice", refused.Message);
    }

    private static Task<int> CoversAsync(IPage page)
        => page.EvaluateAsync<int>(
            "() => { const l = document.getElementById('cueline-redact'); return l ? [...l.children].filter(c => c.style.display !== 'none').length : 0; }");

    private static Task NextFrameAsync(IPage page)
        => page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r())))");

    private static async Task WaitForAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 50; i++)
        {
            if (await condition())
                return;

            await Task.Delay(40);
        }

        Assert.Fail("The condition never held.");
    }

    private static Task WaitForAsync(Func<bool> condition) => WaitForAsync(() => Task.FromResult(condition()));

    /// <summary>One pixel of a screenshot, read by drawing it on a canvas in a page of its own.</summary>
    internal static async Task<(int R, int G, int B)> PixelAsync(IPage page, byte[] png, int x, int y)
    {
        var reader = await page.Context.NewPageAsync();

        try
        {
            var rgba = await reader.EvaluateAsync<int[]>(
                """
                async ([data, x, y]) => {
                    const img = new Image();
                    img.src = 'data:image/png;base64,' + data;
                    await img.decode();
                    const canvas = document.createElement('canvas');
                    canvas.width = img.width;
                    canvas.height = img.height;
                    const g = canvas.getContext('2d');
                    g.drawImage(img, 0, 0);
                    return Array.from(g.getImageData(x, y, 1, 1).data);
                }
                """,
                new object[] { Convert.ToBase64String(png), x, y });

            return (rgba[0], rgba[1], rgba[2]);
        }
        finally
        {
            await reader.CloseAsync();
        }
    }
}

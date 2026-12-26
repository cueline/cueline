using System.Text.Json;

using Cueline.Artifacts;

using Microsoft.Playwright;

namespace Cueline.Browser.Tests;

/// <summary>
/// Where the covers sit among what a page draws over itself, under a scaled root, over text split by
/// markup, and in the frames recorded as an element appears.
/// </summary>
[Collection(BrowserCollection.Name)]
public class RedactionLayerTests(Browser browser) : BrowserTest(browser)
{
    private const string Secret =
        "<p id=\"secret\" style=\"position:absolute;left:100px;top:100px;margin:0;font:40px monospace;background:#fff;color:#000\">alice@example.com</p>";

    private const string Bare = "margin:0;border:0;padding:0;position:fixed;left:0;top:0;width:700px;height:300px;background:#fff";

    private static readonly (int R, int G, int B) Red = (255, 0, 0);

    private static readonly RedactLook Look = new(RedactLook.Box, "#ff0000", [], [], []);

    /// <summary>
    /// Why: data in a popup is as much on the film as data in the page; covers must not end up under it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("modal")]
    [InlineData("popover")]
    [InlineData("zindex")]
    [InlineData("fullscreen")]
    public async Task Covers_land_above_what_the_page_draws_over_itself(string kind)
    {
        var body = kind switch
        {
            "modal" => $"<dialog id=\"o\" style=\"{Bare}\">{Secret}</dialog>",
            "popover" => $"<div id=\"o\" popover=\"manual\" style=\"{Bare}\">{Secret}</div>",
            "zindex" => $"<div id=\"o\" style=\"{Bare};z-index:2147483647;display:none\">{Secret}</div>",
            _ => $"<button id=\"b\" style=\"position:absolute;top:500px\" onclick=\"document.getElementById('o').requestFullscreen()\">full</button><div id=\"o\" style=\"background:#fff;position:relative\">{Secret}</div>",
        };
        var (page, stage) = await ShowAsync(body);
        await CoverAsync(stage, Redaction.Selector("#secret"));

        switch (kind)
        {
            case "modal":
                await page.EvaluateAsync("() => document.getElementById('o').showModal()");
                break;
            case "popover":
                await page.EvaluateAsync("() => document.getElementById('o').showPopover()");
                break;
            case "zindex":
                await page.EvaluateAsync("() => document.getElementById('o').style.display = 'block'");
                break;
            default:
                await page.ClickAsync("#b");
                await page.WaitForFunctionAsync("() => !!document.fullscreenElement");
                break;
        }

        await NextFrameAsync(page);

        Assert.Equal(Red, await AtAsync(page, page.Locator("#secret")));
    }

    /// <summary>
    /// Why: a dialog closed and shown again enters the top layer anew, over covers lifted before.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("modal")]
    [InlineData("popover")]
    public async Task Covers_stay_above_a_popup_shown_again(string kind)
    {
        var (open, close) = kind == "modal" ? ("showModal()", "close()") : ("showPopover()", "hidePopover()");
        var (page, stage) = await ShowAsync(kind == "modal"
            ? $"<dialog id=\"o\" style=\"{Bare}\">{Secret}</dialog>"
            : $"<div id=\"o\" popover=\"manual\" style=\"{Bare}\">{Secret}</div>");
        await CoverAsync(stage, Redaction.Selector("#secret"));

        for (var i = 0; i < 2; i++)
        {
            await page.EvaluateAsync($"() => document.getElementById('o').{open}");
            await NextFrameAsync(page);

            Assert.Equal(Red, await AtAsync(page, page.Locator("#secret")));

            await page.EvaluateAsync($"() => document.getElementById('o').{close}");
            await NextFrameAsync(page);
        }
    }

    /// <summary>
    /// Why: a fixed rectangle names no element, so it has to be over whatever opens there.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_fixed_rectangle_covers_a_popup_opened_over_it_and_the_clapper_covers_the_rectangle()
    {
        var (page, stage) = await ShowAsync($"<dialog id=\"o\" style=\"{Bare}\">{Secret}</dialog>");
        await CoverAsync(stage, Redaction.Rectangle(90, 90, 500, 80));

        await page.EvaluateAsync("() => document.getElementById('o').showModal()");
        await NextFrameAsync(page);

        Assert.Equal(Red, await AtAsync(page, page.Locator("#secret")));

        await page.EvaluateAsync("() => document.getElementById('o').close()");
        await page.EvaluateAsync(BrowserScripts.Read(typeof(PlaywrightSession).Assembly, BrowserScripts.Slate));
        await page.EvaluateAsync("colour => window.__cuelineSlate.show(colour)", PlaywrightSlate.Color);
        await NextFrameAsync(page);

        var png = await page.ScreenshotAsync();
        var (r, g, b) = await RedactionTests.PixelAsync(page, png, 300, 120);

        Assert.True(r > 240 && g < 10 && b > 240, $"The clapper is not on top: {r},{g},{b}");
    }

    /// <summary>
    /// Why: zoom or a transform on the root scales the covers again; they must still sit on the element.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("html{zoom:1.5}")]
    [InlineData("html{transform:scale(1.25);transform-origin:0 0}")]
    [InlineData("html{transform:translate(40px,30px)}")]
    [InlineData("body{zoom:1.5}")]
    public async Task A_cover_matches_its_element_under_a_scaled_or_moved_root(string css)
    {
        var (page, stage) = await ShowAsync($"<style>{css}</style>{Secret}");
        await CoverAsync(stage, Redaction.Selector("#secret"));
        await NextFrameAsync(page);

        var off = await page.EvaluateAsync<double[]>(
            "() => { const e = document.getElementById('secret').getBoundingClientRect();" +
            " const c = document.querySelector('#cueline-redact > div').getBoundingClientRect();" +
            " return [c.left - (e.left - 2), c.top - (e.top - 2), c.width - (e.width + 4), c.height - (e.height + 4)]; }");

        Assert.All(off, d => Assert.InRange(d, -1, 1));
    }

    /// <summary>
    /// Why: applications style or break an address with markup; both halves are still the address.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("jan<b>@</b>firma.pl")]
    [InlineData("<span id=\"a\">jan@</span><br>firma.pl")]
    [InlineData("jan@<br>firma.pl")]
    public async Task Covers_an_address_split_by_markup(string markup)
    {
        var (page, stage) = await ShowAsync(
            $"<p id=\"mail\" style=\"position:absolute;left:100px;top:100px;margin:0;font:40px monospace;line-height:60px;background:#fff\">{markup}</p>");
        await CoverAsync(stage, Redaction.Text("email"));
        await NextFrameAsync(page);

        var box = (await page.Locator("#mail").BoundingBoxAsync())!;
        var png = await page.ScreenshotAsync();
        var twoLines = box.Height > 90;

        // The first character and the last: the start and the end of the address.
        Assert.Equal(Red, await RedactionTests.PixelAsync(page, png, (int)box.X + 3, (int)box.Y + 30));

        var last = await page.EvaluateAsync<double[]>(
            "() => { const n = document.getElementById('mail').lastChild; const r = document.createRange();" +
            " r.setStart(n, n.nodeValue.length - 1); r.setEnd(n, n.nodeValue.length);" +
            " const b = r.getBoundingClientRect(); return [b.right - 1, b.top + 3]; }");

        Assert.Equal(Red, await RedactionTests.PixelAsync(page, png, (int)last[0], (int)last[1]));
        Assert.Equal(markup.Contains("<br>", StringComparison.Ordinal), twoLines);
    }

    /// <summary>
    /// Why: the screencast is what the film is made of; an element an animation frame adds must not be in
    /// one recorded frame without its cover.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("selector")]
    [InlineData("pattern")]
    public async Task No_recorded_frame_shows_an_element_added_in_an_animation_frame(string by)
    {
        // Black on black where uncovered, so a frame without the cover cannot be mistaken for anything.
        const string Html = """
            <body style="margin:0;background:#fff"><script>
            let n = 0;
            window.done = false;
            function step() {
                document.getElementById('secret')?.remove();
                if (n++ >= 40) { window.done = true; return; }
                if (n % 2) {
                    const p = document.createElement('p');
                    p.id = 'secret';
                    p.style.cssText = 'position:absolute;left:100px;top:100px;width:500px;height:80px;margin:0;background:#000;color:#000';
                    p.textContent = 'alice@example.com alice@example.com';
                    document.body.appendChild(p);
                }
                setTimeout(() => requestAnimationFrame(step), 60);
            }
            window.go = () => requestAnimationFrame(step);
            </script></body>
            """;
        var (page, stage) = await ShowAsync("");
        await page.RouteAsync("http://atlas.test/**", r => r.FulfillAsync(new() { ContentType = "text/html", Body = Html }));
        await CoverAsync(stage, by == "selector" ? Redaction.Selector("#secret") : Redaction.Text("email"));
        await page.GotoAsync("http://atlas.test/");

        var frames = new List<string>();
        var cdp = await page.Context.NewCDPSessionAsync(page);
        cdp.Event("Page.screencastFrame").OnEvent += (_, e) =>
        {
            var frame = (JsonElement)e!;

            lock (frames)
                frames.Add(frame.GetProperty("data").GetString()!);

            _ = cdp.SendAsync("Page.screencastFrameAck", new() { ["sessionId"] = frame.GetProperty("sessionId").GetInt32() });
        };

        await cdp.SendAsync("Page.startScreencast", new() { ["format"] = "png", ["everyNthFrame"] = 1 });
        await page.EvaluateAsync("() => window.go()");
        await page.WaitForFunctionAsync("() => window.done");
        await cdp.SendAsync("Page.stopScreencast");

        string[] recorded;

        lock (frames)
            recorded = [.. frames];

        var seen = new List<(int R, int G, int B)>();

        foreach (var data in recorded)
        {
            // The left edge of the element, inside it, clear of any glyph.
            var (r, g, b) = await RedactionTests.PixelAsync(page, Convert.FromBase64String(data), 101, 108);
            seen.Add((r, g, b));
        }

        Assert.Contains(Red, seen);
        Assert.All(seen, p => Assert.True(p == Red || p == (255, 255, 255), $"A frame shows {p} where the address is."));
    }

    private static Task CoverAsync(IPlaywrightStage stage, Redaction redaction) => CoverCoreAsync((PlaywrightStage)stage, redaction);

    private static async Task CoverCoreAsync(PlaywrightStage stage, Redaction redaction)
    {
        await stage.StartRedactionAsync(Look);
        await stage.RedactAsync([redaction]);
    }

    private static async Task<(int R, int G, int B)> AtAsync(IPage page, ILocator element)
    {
        var box = (await element.BoundingBoxAsync())!;
        var png = await page.ScreenshotAsync();

        return await RedactionTests.PixelAsync(page, png, (int)(box.X + 3), (int)(box.Y + 3));
    }

    private static Task NextFrameAsync(IPage page)
        => page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r())))");
}

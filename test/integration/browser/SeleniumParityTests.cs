using Cueline.Artifacts;
using Cueline.Selenium;

using OpenQA.Selenium;

namespace Cueline.Browser.Tests;

/// <summary>
/// Covering data, photographing an element for an inset and reporting a failed step on Selenium, against
/// a real headless Chrome — the Playwright path's own cases (RedactionTests, InsetCaptureTests), held to
/// the same answers.
/// </summary>
[Collection(BrowserCollection.Name)]
public sealed class SeleniumParityTests : IDisposable
{
    private const string Secret =
        "<p id=\"secret\" style=\"position:absolute;left:100px;top:100px;margin:0;font:40px sans-serif;background:#fff;color:#000\">alice@example.com</p>";

    private const string Box =
        "<button id=\"go\" style=\"position:absolute;left:300px;top:200px;width:120px;height:40px\">Go</button>";

    private static readonly RedactLook Red = new(RedactLook.Box, "#ff0000", ["#secret"], [], []);

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-selenium-parity-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: the raw pixels must never leave the browser — a screenshot, which is what the guide's stills,
    /// the insets and the screencast are made of, shows the cover where the data was. The project's
    /// look.redact reaches a Selenium run as it reaches a Playwright one.
    /// </summary>
    [Fact]
    public async Task Covers_a_selector_s_element_in_a_screenshot_of_the_page()
    {
        await using var session = await OpenAsync(Secret, Red);

        await session.Stage.RefreshRedactionAsync();

        var png = ((ITakesScreenshot)session.Driver).GetScreenshot().AsByteArray;
        var secret = session.Driver.FindElement(By.Id("secret"));

        Assert.Equal((255, 0, 0), Pixel(session.Driver, png, secret.Location.X + (secret.Size.Width / 2), secret.Location.Y + (secret.Size.Height / 2)));
        Assert.Equal((255, 255, 255), Pixel(session.Driver, png, 20, 20));
    }

    /// <summary>
    /// Why: on Chromium the covers are in every document the page loads, before its own scripts — the
    /// first frame of the next page is covered too — and each covered place counts once in the render
    /// report, across navigations.
    /// </summary>
    [Fact]
    public async Task Covers_the_next_page_from_its_first_frame_and_counts_each_place_once()
    {
        var session = await OpenAsync(Secret, Red with { Style = RedactLook.Blur });

        try
        {
            await session.Stage.RefreshRedactionAsync();

            session.Driver.Navigate().GoToUrl(Page(Secret + "<p>the second page</p>"));
            NextFrame(session.Driver);

            Assert.Equal(1, Covers(session.Driver));
            Assert.Contains("blur(", (string)Run(session.Driver, "return document.querySelector('#cueline-redact > div').style.cssText;")!, StringComparison.Ordinal);
        }
        finally
        {
            await session.DisposeAsync();
        }

        Assert.Equal(2, session.RedactedPlaces);
    }

    /// <summary>
    /// Why: ".Redact(() => By…)" covers what the By finds, and keeps covering it when the application draws
    /// the element anew — it is found again while the story plays.
    /// </summary>
    [Fact]
    public async Task Covers_a_by_s_element_and_finds_it_again_when_it_is_drawn_anew()
    {
        await using var session = await OpenAsync("<div id=\"box\"><span id=\"name\">Anna Nowak</span></div>");

        await session.Stage.RedactAsync([Redaction.Element(() => By.Id("name"))]);

        Assert.Equal(1, Covers(session.Driver));

        Run(session.Driver, "document.getElementById('box').innerHTML = '<span id=\"name\">Anna Nowak</span>';");

        await WaitForAsync(() => Covers(session.Driver) == 1 && Tagged(session.Driver));
    }

    /// <summary>
    /// Why: a browser with no DevTools has no way to put the covers into a document before it paints, so
    /// they are put back while the story plays: a page navigated to is covered a moment later, not never.
    /// </summary>
    [Fact]
    public async Task Covers_again_after_a_navigation_on_a_stage_without_devtools()
    {
        var options = new SeleniumOptions { Width = 1280, Height = 720 };
        var driver = SeleniumOptions.Chrome(options);

        try
        {
            driver.Navigate().GoToUrl(Page("<p>nothing yet</p>"));

            var stage = new SeleniumStage(driver, Tempo.Human);

            await stage.StartRedactionAsync(Red);

            driver.Navigate().GoToUrl(Page(Secret));

            await WaitForAsync(() => Covers(driver) == 1);
            await stage.PauseRedactionAsync();

            Assert.Equal(1, stage.RedactedPlaces);
        }
        finally
        {
            driver.Quit();
            driver.Dispose();
        }
    }

    /// <summary>
    /// Why: covering is for a run somebody watches; a plain test run injects nothing into the application,
    /// covers included.
    /// </summary>
    [Fact]
    public async Task Injects_nothing_on_a_run_nobody_watches()
    {
        await using var session = await OpenAsync(Secret, Red, watched: false);

        await session.Stage.RedactAsync([Redaction.Selector("#secret")]);

        Assert.Equal(false, Run(session.Driver, "return !!window.__cuelineRedact;"));
        Assert.Null(session.RedactedPlaces);
    }

    /// <summary>
    /// Why: .NET checks a pattern when the story is read, but the page is what matches it; a pattern
    /// JavaScript cannot read would cover nothing without a word, so it stops the run instead.
    /// </summary>
    [Fact]
    public async Task Refuses_a_pattern_the_page_cannot_read()
    {
        await using var session = await OpenAsync(Secret);

        var refused = await Assert.ThrowsAsync<CuelineException>(() => session.Stage.RedactAsync([Redaction.Text("(?i)alice")]));

        Assert.Contains("(?i)alice", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an inset on Selenium is the picture Playwright takes of the same page — the element with room
    /// round it, a region with one element inside it boxed, the window slid along the page at its edge —
    /// and the page is left exactly as it was: the box is drawn when the film is cut.
    /// </summary>
    [Fact]
    public async Task Photographs_an_element_as_the_playwright_package_does()
    {
        await using var session = await OpenAsync(
            Box +
            "<button id=\"edge\" style=\"position:absolute;left:4px;top:4px;width:100px;height:30px\">Edge</button>" +
            "<form id=\"f\" style=\"position:absolute;left:200px;top:400px;width:400px;height:60px\">" +
            "<input id=\"q\" style=\"position:absolute;left:10px;top:10px;width:300px;height:40px;box-sizing:border-box\"></form>",
            watched: false);

        var before = session.Driver.PageSource;

        var element = await InsetSource.Element(() => By.Id("go"), padding: 40).TakeOn!(session.Stage);
        var region = await InsetSource.Element(() => By.Id("f"), highlight: () => By.Id("q")).TakeOn!(session.Stage);
        var edge = await InsetSource.Element(() => By.Id("edge")).TakeOn!(session.Stage);

        Assert.Equal((200, 120), (element.Width, element.Height));
        Assert.Equal(new PixelRect(40, 40, 120, 40), element.Highlight);

        Assert.Equal((440, 100), (region.Width, region.Height));
        Assert.Equal(new PixelRect(30, 30, 300, 40), region.Highlight);
        Assert.Equal(1, region.Density);

        Assert.Equal((140, 70), (edge.Width, edge.Height));
        Assert.Equal(new PixelRect(4, 4, 100, 30), edge.Highlight);

        Assert.Equal(before, session.Driver.PageSource);
    }

    /// <summary>
    /// Why: an element kept from a page the story has left is gone for good, and one like it must not take
    /// the other covers with it: what the next By finds is data too.
    /// </summary>
    [Fact]
    public async Task Covers_what_is_there_when_another_element_went_with_its_page()
    {
        await using var session = await OpenAsync("<span id=\"name\">Anna Nowak</span>");

        var kept = session.Driver.FindElement(By.Id("name"));

        await session.Stage.RedactAsync([Redaction.Element(() => kept)]);

        session.Driver.Navigate().GoToUrl(Page("<a id=\"phone\" href=\"#\">600 100 200</a><p id=\"mail\">alice@example.com</p>"));

        await session.Stage.RedactAsync([Redaction.Element(() => By.Id("mail")), Redaction.Element(() => By.LinkText("600 100 200"))]);

        Assert.Equal(2, Covers(session.Driver));
    }

    /// <summary>
    /// Why: a step's cover is asked for before its action, so the element is often not on the page yet —
    /// nothing to cover, as on Playwright, whichever way the story finds it.
    /// </summary>
    [Fact]
    public async Task Waits_for_an_element_that_is_not_on_the_page_yet()
    {
        await using var session = await OpenAsync("<div id=\"box\"></div>");

        await session.Stage.RedactAsync([Redaction.Element(() => session.Driver.FindElement(By.Id("name")))]);

        Run(session.Driver, "document.getElementById('box').innerHTML = '<span id=\"name\">Anna Nowak</span>';");

        await WaitForAsync(() => Covers(session.Driver) == 1);
    }

    /// <summary>
    /// Why: a selector the page cannot read covers nothing; before a picture that is said aloud.
    /// </summary>
    [Fact]
    public async Task Refuses_a_by_the_page_cannot_read()
    {
        await using var session = await OpenAsync(Secret);

        var refused = await Assert.ThrowsAsync<CuelineException>(
            () => session.Stage.RedactAsync([Redaction.Element(() => By.CssSelector("p[["))]));

        Assert.Contains("p[[", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the covers are looked after while the story plays, and that must not answer a question the
    /// application asks: a confirm() stays open until the story answers it.
    /// </summary>
    [Fact]
    public async Task Leaves_the_application_s_dialogs_to_the_story()
    {
        await using var session = await OpenAsync(Secret + "<button id=\"ask\" onclick=\"window.answer = confirm('Sure?')\">Ask</button>", Red);

        await session.Stage.RedactAsync([Redaction.Element(() => By.Id("secret"))]);

        session.Driver.FindElement(By.Id("ask")).Click();

        await Task.Delay(10 * SeleniumRedactor.PollMs, TestContext.Current.CancellationToken);

        session.Driver.SwitchTo().Alert().Accept();

        Assert.Equal(true, Run(session.Driver, "return window.answer;"));
    }

    /// <summary>
    /// Why: an element below the fold is scrolled to first, and the picture is of where it is then — with
    /// its cover on it — also on a page that scrolls smoothly, and inside a frame.
    /// </summary>
    [Fact]
    public async Task Photographs_an_element_on_a_scrolled_page_with_its_cover()
    {
        const string Far =
            "<style>html{scroll-behavior:smooth}</style><div style=\"height:4000px\"></div>" +
            "<p id=\"secret\" style=\"position:absolute;left:300px;top:2000px;width:120px;height:40px;margin:0;background:#00ff00\">x</p>";

        await using var session = await OpenAsync(Far, Red);

        var picture = await InsetSource.Element(() => By.Id("secret"), padding: 40).TakeOn!(session.Stage);

        Assert.Equal((200, 120), (picture.Width, picture.Height));
        Assert.Equal(new PixelRect(40, 40, 120, 40), picture.Highlight);
        Assert.Equal((255, 0, 0), Pixel(session.Driver, picture.Png, 100, 60));
        Assert.Equal((255, 255, 255), Pixel(session.Driver, picture.Png, 10, 10));

        session.Driver.Navigate().GoToUrl(Page(
            "<iframe id=\"in\" style=\"position:absolute;left:200px;top:1500px;width:600px;height:300px;border:5px solid #000\" " +
            "srcdoc=\"<body style='margin:0'><p id='inner' style='position:absolute;left:100px;top:100px;width:120px;height:40px;margin:0;background:#00ff00'></p>\"></iframe>"));
        session.Driver.SwitchTo().Frame("in");

        var framed = await InsetSource.Element(() => By.Id("inner"), padding: 40).TakeOn!(session.Stage);

        session.Driver.SwitchTo().DefaultContent();

        Assert.Equal((0, 255, 0), Pixel(session.Driver, framed.Png, 100, 60));
        Assert.Equal((0, 255, 0), Pixel(session.Driver, framed.Png, 42, 42));
        Assert.Equal((255, 255, 255), Pixel(session.Driver, framed.Png, 37, 37));
    }

    /// <summary>
    /// Why: failure.json tells cueline and the MCP server which step stopped and what it was waiting for;
    /// a Selenium step that cannot find its element is reported with the By, as Selenium writes it.
    /// </summary>
    [Fact]
    public async Task Reports_the_by_a_failed_step_could_not_find()
    {
        await using var session = await OpenAsync(Box, watched: false);

        var failed = await Assert.ThrowsAnyAsync<WebDriverException>(() => session.PlayAsync(
        [
            Step.Do(() => session.Stage.Camera.PointAtAsync(By.Id("go"))).Cue("en", "This is the button."),
            Step.Do(() => Task.FromResult(session.Driver.FindElement(By.Id("missing")))).Cue("en", "And this is nowhere."),
        ]));

        var failure = FailureFile.Describe(failed, "a-story", "en", "frames", null);

        Assert.Equal(2, failure.Step);
        Assert.Equal("And this is nowhere.", failure.Cue["en"]);
        Assert.Equal(nameof(NoSuchElementException), failure.Exception);
        Assert.StartsWith("By.CssSelector: ", failure.Locator, StringComparison.Ordinal);
        Assert.Contains("missing", failure.Locator, StringComparison.Ordinal);
        Assert.Contains(failure.Source, s => s.Contains(nameof(SeleniumParityTests) + ".cs:", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: a cover added by a step must reach the frames already loaded, nested ones too, and looking for
    /// them must leave the story in the frame it was in, or its next command would miss.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_loaded_and_nested_frames_and_stays_in_the_story_s_frame()
    {
        const string Line = "<p id='secret' style='margin:0'>alice@example.com</p>";
        var outer = Line + "<iframe id='inner' srcdoc=\"" + System.Net.WebUtility.HtmlEncode(Line) + "\"></iframe>";

        await using var session = await OpenAsync(
            "<iframe id=\"outer\" style=\"width:600px;height:400px\" srcdoc=\"" + System.Net.WebUtility.HtmlEncode(outer) + "\"></iframe>");

        session.Driver.SwitchTo().Frame("outer");

        await session.Stage.RedactAsync([Redaction.Selector("#secret")]);

        Assert.Equal("outer", Run(session.Driver, "return window.frameElement.id;"));
        Assert.Equal(1, Covers(session.Driver));

        session.Driver.SwitchTo().Frame("inner");

        Assert.Equal(1, Covers(session.Driver));
    }

    /// <summary>
    /// Why: a story inside a frame may still cover something of the main page, and has to find itself in
    /// its frame afterwards.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Covers_a_main_page_element_from_inside_a_frame_and_returns_to_the_frame()
    {
        await using var session = await OpenAsync(
            Secret + "<iframe id=\"outer\" style=\"position:absolute;top:300px\" srcdoc=\"<p>inside</p>\"></iframe>");

        session.Driver.SwitchTo().Frame("outer");

        await session.Stage.RedactAsync([Redaction.Element(() => By.Id("secret"))]);

        Assert.Equal("outer", Run(session.Driver, "return window.frameElement.id;"));

        session.Driver.SwitchTo().DefaultContent();

        Assert.Equal(1, Covers(session.Driver));
    }

    /// <summary>
    /// Why: a refused pattern stops the step, and the picture of that step must still be covered.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_picture_of_a_step_with_a_refused_pattern_still_has_its_covers()
    {
        await using var session = await OpenAsync(Secret, new RedactLook(RedactLook.Box, "#ff0000", [], [], []));
        var path = Path.Combine(Directory.CreateDirectory(root).FullName, "failure.png");

        await Assert.ThrowsAnyAsync<Exception>(() => session.Stage.RedactAsync(
            [Redaction.Element(() => By.Id("secret")), Redaction.Text("(?>nothing)")]));
        await ((IStorySession<ISeleniumStage>)session).PhotographAsync(path);

        var secret = session.Driver.FindElement(By.Id("secret"));

        Assert.Equal((255, 0, 0), Pixel(session.Driver, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken), secret.Location.X + 3, secret.Location.Y + 3));
    }

    private async Task<SeleniumSession> OpenAsync(string body, RedactLook? redact = null, bool watched = true)
        => await SeleniumSession.StartAsync(new SeleniumOptions
        {
            Width = 1280,
            Height = 720,
            Url = Page(body),
            Tempo = Tempo.Fast,
            Redact = redact,

            // A frames-only run: the picture leaves the browser, so what is asked to be covered is covered.
            FramesFolder = watched ? root : null,
        });

    private static string Page(string body) => "data:text/html," + Uri.EscapeDataString($"<body style=\"margin:0\">{body}</body>");

    private static object? Run(IWebDriver driver, string script) => ((IJavaScriptExecutor)driver).ExecuteScript(script);

    private static int Covers(IWebDriver driver)
        => Convert.ToInt32(Run(driver,
            "const l = document.getElementById('cueline-redact'); return l ? [...l.children].filter(c => c.style.display !== 'none').length : 0;"),
            System.Globalization.CultureInfo.InvariantCulture);

    private static bool Tagged(IWebDriver driver) => Run(driver, "return document.getElementById('name').hasAttribute('data-cueline-redact');") is true;

    private static void NextFrame(IWebDriver driver)
        => Run(driver, "return new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r(true))));");

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (condition())
                return;

            await Task.Delay(40);
        }

        Assert.Fail("The condition never held.");
    }

    /// <summary>One pixel of a screenshot, read by drawing it on a canvas the page never shows.</summary>
    private static (int R, int G, int B) Pixel(IWebDriver driver, byte[] png, int x, int y)
    {
        var rgba = ((IJavaScriptExecutor)driver).ExecuteScript(
            """
            const [data, x, y] = arguments;
            return (async () => {
                const img = new Image();
                img.src = 'data:image/png;base64,' + data;
                await img.decode();
                const canvas = document.createElement('canvas');
                canvas.width = img.width;
                canvas.height = img.height;
                const g = canvas.getContext('2d');
                g.drawImage(img, 0, 0);
                return Array.from(g.getImageData(x, y, 1, 1).data);
            })();
            """,
            Convert.ToBase64String(png), x, y) as IReadOnlyList<object>
            ?? throw new InvalidOperationException("The screenshot could not be read.");

        return (Convert.ToInt32(rgba[0], System.Globalization.CultureInfo.InvariantCulture),
            Convert.ToInt32(rgba[1], System.Globalization.CultureInfo.InvariantCulture),
            Convert.ToInt32(rgba[2], System.Globalization.CultureInfo.InvariantCulture));
    }
}

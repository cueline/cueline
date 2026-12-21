using System.Diagnostics;

using Cueline.Render;
using Cueline.Selenium;

using OpenQA.Selenium;

namespace Cueline.Browser.Tests;

/// <summary>
/// Cueline on Selenium WebDriver, against a real Chrome — and against the Playwright path it promises
/// to film like. Chrome is found, and its driver downloaded, by Selenium Manager.
/// </summary>
[Collection(BrowserCollection.Name)]
public sealed class SeleniumTests(Browser browser) : IDisposable
{
    private const string Body =
        "<body style=\"margin:0;height:3000px;font:16px sans-serif\">" +
        "<h1 id=\"title\" style=\"position:absolute;left:40px;top:30px;width:400px;height:40px;margin:0\">A page</h1>" +
        "<input id=\"name\" style=\"position:absolute;left:40px;top:120px;width:300px;height:30px;box-sizing:border-box\">" +
        "<button id=\"far\" style=\"position:absolute;left:600px;top:2200px;width:160px;height:44px\" " +
        "onclick=\"this.textContent='done'\">Far below</button>" +
        "</body>";

    /// <summary>Quick, but with an audience: everything drawn, the page travelling as look.js decides.</summary>
    private static readonly Tempo Quick = Tempo.Human with { CursorTravel = TimeSpan.FromMilliseconds(60), ScrollDuration = TimeSpan.FromMilliseconds(60), PauseAfterStep = TimeSpan.FromMilliseconds(20), TypingDelay = TimeSpan.Zero };

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-selenium-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: one story on Selenium and on Playwright has to make the same film, and what frames a film —
    /// a close-up, an inset, the guide's picture of a control — is the box each step touched. The same
    /// story, on the same page at the same size, played through both, must number the same steps and
    /// write down the same boxes: a button far below the fold reached by the same travel, a field
    /// typed into, a heading pointed at. Fixed sizes, so no font can move a box.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_selenium_story_touches_the_same_boxes_as_its_playwright_twin()
    {
        var context = await browser.Instance.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 720 } });
        var page = await context.NewPageAsync();

        await page.GotoAsync(Page);

        var stage = new PlaywrightStage(page, Quick);
        var playwright = await stage.PlayAsync(
        [
            Step.Do(() => page.Locator("#far").OnCamera(stage.Camera).ClickAsync()).Cue("en", "Press the button far below."),
            Step.Do(() => page.Locator("#name").OnCamera(stage.Camera).TypeAsync("Ada")).Cue("en", "Type a name."),
            Step.Do(() => page.Locator("#title").OnCamera(stage.Camera).PointAtAsync()).Cue("en", "This is the title."),
            Step.Still().Cue("en", "That is all."),
        ]);

        await context.CloseAsync();

        await using var session = await SeleniumSession.StartAsync(new SeleniumOptions { Width = 1280, Height = 720, Url = Page, Tempo = Quick });
        var camera = session.Stage.Camera;

        var selenium = await session.PlayAsync(
        [
            Step.Do(() => By.Id("far").OnCamera(camera).ClickAsync()).Cue("en", "Press the button far below."),
            Step.Do(() => session.Driver.FindElement(By.Id("name")).OnCamera(camera).TypeAsync("Ada")).Cue("en", "Type a name."),
            Step.Do(() => camera.PointAtAsync(By.Id("title"))).Cue("en", "This is the title."),
            Step.Still().Cue("en", "That is all."),
        ]);

        Assert.Equal("done", session.Driver.FindElement(By.Id("far")).Text);
        Assert.Equal("Ada", session.Driver.FindElement(By.Id("name")).GetDomProperty("value"));

        Assert.Equal(playwright.Steps.Select(s => s.Number), selenium.Steps.Select(s => s.Number));

        // Not vacuous: the three steps that touch something touched something on both.
        Assert.All(selenium.Steps.Take(3), step => Assert.NotEmpty(step.Marks));

        foreach (var (expected, actual) in playwright.Steps.Zip(selenium.Steps))
        {
            Assert.Equal(expected.Marks.Count, actual.Marks.Count);

            foreach (var (a, b) in expected.Marks.Zip(actual.Marks))
            {
                Assert.True(
                    Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1 && Math.Abs(a.Width - b.Width) <= 1 && Math.Abs(a.Height - b.Height) <= 1,
                    $"Step {expected.Number}: Playwright touched {a}, Selenium {b}.");
            }
        }
    }

    /// <summary>
    /// Why: a Selenium film is recorded from Chrome's own frames, and the renderer lines each take up by
    /// the clapperboard it finds in the video. A recorded take must come out as a video file in the
    /// folder asked for, with the moment the card came down written down, and the card must be there in
    /// the picture for the renderer to find — otherwise every Selenium film stops at the cut.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_recorded_selenium_take_holds_a_clapperboard_the_renderer_finds()
    {
        if (!Ffmpeg())
            Assert.Skip("ffmpeg is not on this machine; recording needs it.");

        var video = Path.Combine(root, "record");

        var session = await SeleniumSession.StartAsync(new SeleniumOptions
        {
            Width = 640,
            Height = 400,
            Url = Page,
            Tempo = Quick,
            VideoDirectory = video,
            SlateHold = TimeSpan.FromMilliseconds(1500),
        });

        try
        {
            await session.PlayAsync([Step.Do(() => session.Stage.Camera.ClickAsync(By.Id("far"))).Cue("en", "Press it.")]);
        }
        finally
        {
            await session.DisposeAsync();
        }

        var take = Assert.Single(session.Takes);

        Assert.NotNull(take.VideoPath);
        Assert.True(new FileInfo(take.VideoPath).Length > 0);
        Assert.NotNull(take.SlateEndedAtMs);

        var found = await new SlateFinder().FindAsync(take.VideoPath, SlateCard.Rgb, TestContext.Current.CancellationToken);

        Assert.NotNull(found);

        // The card came down well inside the take, after the page opened and before the step.
        Assert.InRange(found.Value, 500, take.ClosedAtMs - take.StartedAtMs);
    }

    private static string Page => "data:text/html," + Uri.EscapeDataString(Body);

    private static bool Ffmpeg()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("ffmpeg", "-version") { RedirectStandardOutput = true, UseShellExecute = false });

            process?.StandardOutput.ReadToEnd();
            process?.WaitForExit();

            return process?.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}

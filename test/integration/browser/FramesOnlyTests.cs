using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Browser.Tests;

/// <summary>
/// The guide without a film: each step photographed in the browser as it settles, and guide.html's
/// search box, working in a real browser.
/// </summary>
[Collection(BrowserCollection.Name)]
public sealed class FramesOnlyTests(Browser browser) : BrowserTest(browser), IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-frames-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: --frames-only photographs every step during the run — no video, no narration — with the
    /// control it touched cropped beside it, and every cover already in place: the still shows the
    /// cover, never the data under it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Photographs_each_step_and_its_control_with_the_covers_in_place()
    {
        const string body =
            "<body style=\"margin:0;background:#fff\">" +
            "<button id=\"go\" style=\"position:absolute;left:300px;top:200px;width:120px;height:40px\">Go</button>" +
            "<p id=\"secret\" style=\"position:absolute;left:100px;top:400px;margin:0;font:40px sans-serif\">alice@example.com</p>" +
            "</body>";

        await using var session = await PlaywrightSession.StartAsync(new PlaywrightOptions
        {
            Width = 1280,
            Height = 720,
            Url = "data:text/html," + Uri.EscapeDataString(body),
            FramesFolder = root,
            Tempo = StoryRunCore.FramesTempo,
            Redact = new RedactLook(RedactLook.Box, "#ff0000", [], ["email"], []),
        });

        var timeline = await session.PlayAsync(
            [
                Step.Do(() => session.Page.Locator("#go").OnCamera(session.Stage.Camera).ClickAsync()).Cue("en", "Press Go."),
                Step.Still().Cue("en", "That is all."),
            ],
            new PlayOptions { TakeStill = (step, marks) => session.TakeStillAsync(step, marks) });

        Assert.Equal(new StepStill("stills/step-01.png", "stills/step-01-control.png"), timeline.Steps[0].Still);
        Assert.Equal(new StepStill("stills/step-02.png"), timeline.Steps[1].Still);
        Assert.True(File.Exists(Path.Combine(root, "stills", "step-01.png")));

        var control = InsetPicture.FromPng(await File.ReadAllBytesAsync(Path.Combine(root, "stills", "step-01-control.png"), TestContext.Current.CancellationToken));

        Assert.Equal((180, 100), (control.Width, control.Height));

        var still = await File.ReadAllBytesAsync(Path.Combine(root, "stills", "step-02.png"), TestContext.Current.CancellationToken);
        var secret = (await session.Page.Locator("#secret").BoundingBoxAsync())!;

        Assert.Equal((255, 0, 0), await RedactionTests.PixelAsync(session.Page, still, (int)(secret.X + 20), (int)(secret.Y + (secret.Height / 2))));
        Assert.Equal(1, session.RedactedPlaces);
    }

    /// <summary>
    /// Why: guide.html's search box narrows the page to the steps that hold every word typed, ignoring
    /// case and accents, hides a chapter with nothing left under it, and gives the page back when
    /// cleared — with nothing loaded from anywhere.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Narrows_guide_html_to_the_steps_that_match_what_is_typed()
    {
        Directory.CreateDirectory(root);

        var path = Path.Combine(root, Guide.HtmlFileName);

        await File.WriteAllTextAsync(path, Guide.Html(Plan(), Steps(), "pl"), TestContext.Current.CancellationToken);

        var (page, _) = await ShowAsync(string.Empty, drawn: false);

        await page.GotoAsync(new Uri(path).AbsoluteUri);

        var search = page.Locator("#guide-search");

        await search.FillAsync("DATE");

        Assert.Equal(1, await page.Locator("li.step:visible").CountAsync());
        Assert.Equal("Wybierz datę.", await page.Locator("li.step:visible p").InnerTextAsync());
        Assert.False(await page.Locator("h2").First.IsVisibleAsync());
        Assert.Equal("1 / 3", await page.Locator("#guide-count").InnerTextAsync());

        await search.FillAsync("nic takiego");

        Assert.Equal(0, await page.Locator("li.step:visible").CountAsync());
        Assert.True(await page.Locator("#guide-none").IsVisibleAsync());

        // A link to a step the search hides gives the page back, so the link still lands.
        await page.EvaluateAsync("() => location.hash = '#booking-step-1'");
        await page.WaitForFunctionAsync("() => document.querySelectorAll('li.step:not([hidden])').length === 3");

        Assert.Equal(string.Empty, await search.InputValueAsync());
        Assert.True(await page.Locator("h2").First.IsVisibleAsync());
    }

    private static FilmPlan Plan()
        => new(
            [new FilmSegment(1, 0, 9000)],
            [],
            [new StepFrame(1, 1000), new StepFrame(2, 4000), new StepFrame(3, 7000)],
            9000);

    private static StepsDocument Steps()
        => new("1", "booking", 0, 0, false, ["pl"], new Dictionary<string, string> { ["pl"] = "Rezerwacja" },
        [
            new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["pl"] = new("Na początek", ["Otwórz kalendarz."]) }),
            new StepEntry(2, "action", new Dictionary<string, LineEntry> { ["pl"] = new("Wybór", ["Wybierz pokój."]) }),
            new StepEntry(3, "action", new Dictionary<string, LineEntry> { ["pl"] = new(null, ["Wybierz datę."]) }),
        ]);
}

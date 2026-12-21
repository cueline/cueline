using System.Diagnostics;

namespace Cueline.Browser.Tests;

/// <summary>
/// An element lit on the word the narrator says about it — <c>[[at:save|Save]]</c> in the cue and
/// <c>.At("save", ...)</c> on the step — played in a real browser.
/// </summary>
[Collection(BrowserCollection.Name)]
public class WordLightTests(Browser browser) : BrowserTest(browser)
{
    /// <summary>
    /// Why: on a filmed run the step's word actions happen at the moment voice.json says the word is
    /// said, counted from the start of the step, beside the step's own wait for its sentence — so the
    /// outline appears round "Save" when the narrator says "Save", round "Cancel" when it says
    /// "Cancel", and not at the start of the step.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_filmed_step_lights_each_element_on_its_word()
    {
        var (page, stage) = await ShowAsync(Buttons, highlight: Highlight.Outline);
        var clock = Stopwatch.StartNew();
        var lit = new Dictionary<string, (long Ms, string? Opacity, double? X)>();

        async Task LightAsync(string name)
        {
            var at = clock.ElapsedMilliseconds;

            await stage.Camera.LightAsync(page.GetByTestId(name));

            var outline = page.Locator("#cueline-outline");

            lit[name] = (at, await outline.EvaluateAsync<string>("el => el.style.opacity"), (await outline.BoundingBoxAsync())?.X);
        }

        var timeline = await stage.PlayAsync(
            [
                Step.Still()
                    .Cue("en", "Keep it with [[at:save|Save]], or drop it with [[at:cancel|Cancel]].")
                    .At("save", () => LightAsync("save"))
                    .At("cancel", () => LightAsync("cancel")),
            ],
            new PlayOptions
            {
                Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(1500) },
                WordMarks = new Dictionary<int, IReadOnlyDictionary<string, TimeSpan>>
                {
                    [1] = new Dictionary<string, TimeSpan> { ["save"] = TimeSpan.FromMilliseconds(400), ["cancel"] = TimeSpan.FromMilliseconds(1000) },
                },
            });

        var step = Assert.Single(timeline.Steps);
        var save = await page.GetByTestId("save").BoundingBoxAsync();
        var cancel = await page.GetByTestId("cancel").BoundingBoxAsync();

        Assert.InRange(lit["save"].Ms, 400 - 50, 1000);
        Assert.InRange(lit["cancel"].Ms, 1000 - 50, 1500);
        Assert.Equal("1", lit["save"].Opacity);
        Assert.Equal("1", lit["cancel"].Opacity);
        Assert.InRange(lit["save"].X!.Value, save!.X - 12, save.X);
        Assert.InRange(lit["cancel"].X!.Value, cancel!.X - 12, cancel.X);
        Assert.True(step.EndMs - step.StartMs >= 1500 - 50, $"the step lasted {step.EndMs - step.StartMs} ms");
    }

    /// <summary>
    /// Why: a plain test run has no narrator to keep time with, so a step's word actions run at once,
    /// in order, before its own action — and the step still fails if an element a word lights is not
    /// there, long before anybody pays for a film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_plain_run_does_the_words_first_and_in_order()
    {
        var (page, stage) = await ShowAsync(Buttons, highlight: Highlight.Outline);
        var order = new List<string>();

        await stage.PlayAsync(
        [
            Step.Do(async () =>
                {
                    order.Add("action");
                    await stage.Camera.ClickAsync(page.GetByTestId("save"));
                })
                .Cue("en", "Press [[at:Save]].")
                .At(async () =>
                {
                    order.Add("word");
                    await stage.Camera.LightAsync(page.GetByTestId("save"));
                }),
        ]);

        Assert.Equal(["word", "action"], order);
        Assert.Equal("saved", await page.GetByTestId("save").TextContentAsync());
    }

    private const string Buttons =
        """
        <button data-testid="save" style="position:absolute;left:200px;top:200px;width:120px" onclick="this.textContent='saved'">Save</button>
        <button data-testid="cancel" style="position:absolute;left:700px;top:200px;width:120px">Cancel</button>
        """;
}

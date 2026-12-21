using Cueline.Artifacts;
using Cueline.Selenium;

using OpenQA.Selenium;

namespace Cueline.Tests;

/// <summary>
/// What Selenium shares with Playwright and was missing: covering data, photographing an element for an
/// inset, episodes and the report of a failed step — checked without a browser. The browser side is in
/// the integration tests (Cueline.Browser.Tests.Integration, SeleniumParityTests).
/// </summary>
public sealed class SeleniumParityTests
{
    /// <summary>
    /// Why: a cover on a Selenium film has to look and behave like one on a Playwright film, so the
    /// Selenium package covers with the Playwright package's own redact.js — linked, never forked.
    /// </summary>
    [Fact]
    public void The_selenium_package_covers_with_the_playwright_packages_own_script()
    {
        Assert.Equal(BrowserScripts.Read(typeof(PlaywrightSession).Assembly, "redact.js"), BrowserScripts.Read(typeof(SeleniumSession).Assembly, BrowserScripts.Redact));
    }

    /// <summary>
    /// Why: <c>.Redact(() => By…)</c> is a function, asked when the story plays — the story is read
    /// without a browser, and a By found then would fail that reading.
    /// </summary>
    [Fact]
    public void Redact_with_a_by_names_the_element_to_find_when_the_story_plays()
    {
        var asked = 0;
        var step = Step.Still().Redact(() =>
        {
            asked++;
            return By.Id("email");
        });

        var redaction = Assert.Single(step.Redactions);

        Assert.Equal(RedactionKind.Element, redaction.Kind);
        Assert.Equal(0, asked);
        Assert.Equal(By.Id("email"), redaction.Find!());
    }

    /// <summary>
    /// Why: a Selenium element is found in the browser the story plays in, which only the scene knows —
    /// so a capture made with CaptureOn is handed the scene, and is taken on a filmed run only, like any
    /// other capture.
    /// </summary>
    [Fact]
    public async Task A_capture_on_the_scene_is_handed_the_scene_on_a_filmed_run_only()
    {
        var scenes = new List<IScene>();
        Step[] story =
        [
            Step.Do(() => Task.CompletedTask).Inset(InsetSource.CaptureOn(scene =>
            {
                scenes.Add(scene);
                return Task.FromResult(InsetPicture.FromPng(Png()));
            })),
        ];

        var stage = new PagelessStage();

        await new PagelessStage().PlayAsync(story, new PlayOptions());
        var filmed = await stage.PlayAsync(story, new PlayOptions { CaptureInsets = true });

        Assert.Same(stage, Assert.Single(scenes));
        Assert.NotNull(filmed.Steps[0].Inset);
        Assert.Null(story[0].InsetFrame!.Source.Take);
    }

    /// <summary>
    /// Why: a Selenium element is found in a Selenium browser; an inset of one on any other stage is a
    /// mistake worth naming rather than a null reference in the middle of a recording.
    /// </summary>
    [Fact]
    public async Task A_selenium_inset_on_another_stage_says_what_is_wrong()
    {
        var inset = InsetSource.Element(() => By.Id("search"));

        var thrown = await Assert.ThrowsAsync<CuelineException>(() => inset.TakeOn!(new PagelessStage()));

        Assert.Contains("Selenium stage", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: <c>cueline</c> and the MCP server tell an agent which element a failed step was waiting for.
    /// On Selenium that is the By, as Selenium writes it — named by Cueline's own wait, or read back from
    /// WebDriver's "no such element", also when a wait has wrapped it in a timeout.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_by_a_failed_selenium_step_was_waiting_for()
    {
        Assert.Equal(
            "By.CssSelector: input[name='search']",
            FailureFile.LocatorIn("Waited 30 s for By.CssSelector: input[name='search'] until it could take a click, on 'Atlas of Elsewhere' at https://example.com/."));

        var missing = new NoSuchElementException(
            "no such element: Unable to locate element: {\"method\":\"css selector\",\"selector\":\"[id=\\\"toc-Harbour\\\"] > a\"}\n  (Session info: chrome=131.0)");

        Assert.Equal("By.CssSelector: [id=\"toc-Harbour\"] > a", FailureFile.LocatorIn(missing.Message));

        var failure = FailureFile.Describe(
            new WebDriverTimeoutException("Timed out after 30 seconds", missing), "reading-an-entry", "en", "record", null);

        Assert.Equal("WebDriverTimeoutException", failure.Exception);
        Assert.Equal("By.CssSelector: [id=\"toc-Harbour\"] > a", failure.Locator);
    }

    [Fact]
    public void A_selenium_run_is_not_an_episode_until_it_is_given_a_host()
    {
        var host = new SeleniumRun(typeof(SeleniumParityTests));
        var episode = new SeleniumRun(typeof(SeleniumParityTests));

        Assert.False(episode.IsEpisode);

        episode.PlayOn(host);

        Assert.True(episode.IsEpisode);
        Assert.False(host.IsEpisode);
        Assert.Throws<CuelineException>(() => host.PlayOn(host));
    }

    /// <summary>
    /// Why: an episode that opened a browser of its own would play on a page nobody signed in to, and the
    /// host would carry on without the state the episode was there to create. Its stage is the host's.
    /// </summary>
    [Fact]
    public async Task A_selenium_episode_opens_no_browser_of_its_own()
    {
        var host = new SeleniumRun(typeof(SeleniumParityTests));
        var episode = new SeleniumRun(typeof(SeleniumParityTests));

        episode.PlayOn(host);

        var thrown = await Assert.ThrowsAsync<CuelineException>(() => episode.OpenAsync());

        Assert.Contains("host's browser", thrown.Message, StringComparison.Ordinal);

        // Before the host has a browser, the episode has none either — and says so in the same words.
        Assert.Contains("no browser yet", Assert.Throws<CuelineException>(() => episode.Stage.Driver).Message, StringComparison.Ordinal);
    }

    /// <summary>The first 24 bytes of a 2×1 PNG — all that is ever read of one here.</summary>
    private static byte[] Png() =>
        [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0, 2, 0, 0, 0, 1];
}

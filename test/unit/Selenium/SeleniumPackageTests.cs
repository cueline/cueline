using Cueline.Selenium;

namespace Cueline.Tests;

public sealed class SeleniumPackageTests
{
    /// <summary>
    /// Why: a Selenium film has to look like a Playwright film, so the Selenium package draws with the
    /// Playwright package's own cursor, light, clapperboard and filming notice — linked, never forked.
    /// A copy that drifted would put a different cursor in half the films without anybody choosing it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("cursor.js")]
    [InlineData("look.js")]
    [InlineData("slate.js")]
    [InlineData("filming.js")]
    public void The_selenium_package_draws_with_the_playwright_packages_own_scripts(string file)
    {
        Assert.Equal(BrowserScripts.Read(typeof(PlaywrightSession).Assembly, file), BrowserScripts.Read(typeof(SeleniumSession).Assembly, file));
    }

    /// <summary>
    /// Why: a story is read with no browser at all, before anything is recorded, and a Selenium story
    /// mentions its stage and camera while it is read — a part spliced in takes the stage, a page object
    /// takes the camera. Both must be there before the browser is, and asking for the driver then must
    /// fail with the explanation, not with a null reference.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_selenium_story_can_name_its_stage_and_camera_before_there_is_a_browser()
    {
        var run = new SeleniumRun(typeof(SeleniumPackageTests));

        Assert.NotNull(run.Stage);
        Assert.NotNull(run.Camera);

        var error = Assert.Throws<CuelineException>(() => run.Stage.Driver);

        Assert.Contains("no browser yet", error.Message, StringComparison.Ordinal);
    }
}

using Cueline.Selenium;

namespace Cueline.Tests;

/// <summary>
/// The scripts both browser packages draw with: every one embedded in each package, and the click ring
/// handed to the cursor script as the page reads it.
/// </summary>
public sealed class BrowserScriptsTests
{
    [Theory]
    [InlineData(BrowserScripts.Cursor, "__cuelineCursor")]
    [InlineData(BrowserScripts.Look, "__cuelineLook")]
    [InlineData(BrowserScripts.Slate, "__cuelineSlate")]
    [InlineData(BrowserScripts.Filming, "cuelineRecording")]
    [InlineData(BrowserScripts.Redact, "__cuelineRedact")]
    public void Every_script_is_embedded_in_both_browser_packages(string file, string global)
    {
        Assert.Contains(global, BrowserScripts.Read(typeof(PlaywrightSession).Assembly, file), StringComparison.Ordinal);
        Assert.Contains(global, BrowserScripts.Read(typeof(SeleniumSession).Assembly, file), StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_script_is_a_hard_failure()
        => Assert.Throws<CuelineException>(() => BrowserScripts.Read(typeof(SeleniumSession).Assembly, "missing.js"));

    [Fact]
    public void Hands_the_click_ring_to_the_cursor_script()
    {
        Assert.Equal(
            "window.__cuelineClick = { color: '#ff3b30', size: 44, shown: true };",
            BrowserScripts.ClickMarkSetting(ClickMark.Default));
        Assert.Contains("shown: false", BrowserScripts.ClickMarkSetting(ClickMark.None), StringComparison.Ordinal);
    }
}

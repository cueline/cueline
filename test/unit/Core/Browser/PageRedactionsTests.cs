namespace Cueline.Tests;

/// <summary>What both browser packages hand <c>redact.js</c>, written by one <see cref="PageRedactions"/>.</summary>
public sealed class PageRedactionsTests
{
    /// <summary>
    /// Why: <c>redact.js</c> reads camel-case names; the Playwright and Selenium redactors serialise through
    /// this one method, so a change here reaches both packages alike.
    /// </summary>
    [Fact]
    public void ToJson_writes_the_names_redact_js_reads()
    {
        var look = RedactLook.Default with { Selectors = [".email"] };

        var json = PageRedactions.ToJson(PageRedactions.ProjectSettings(look));

        Assert.Equal("""{"style":"box","color":"#111111","selectors":[".email"],"patterns":[]}""", json);
    }

    /// <summary>Why: Selenium hands the page every setting so far at once, a list of differently shaped objects.</summary>
    [Fact]
    public void ToJson_writes_each_setting_of_a_list_by_its_own_shape()
    {
        List<object> settings = [new { Selectors = new[] { "#a" } }, new { Rects = new[] { 1 } }];

        Assert.Equal("""[{"selectors":["#a"]},{"rects":[1]}]""", PageRedactions.ToJson(settings));
    }
}

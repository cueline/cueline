namespace Cueline.Tests;

/// <summary>A step's covers, split into what the page finds itself and what the story finds.</summary>
public sealed class PageRedactionsSplitTests
{
    [Fact]
    public void Splits_a_steps_covers_by_who_finds_them()
    {
        Func<object> find = () => "the element";
        var look = RedactLook.Default with { Style = "blur" };

        var (settings, elements) = PageRedactions.Split(
            look,
            [Redaction.Selector(".email"), Redaction.Text("email"), Redaction.Text("secret"), Redaction.Rectangle(1, 2, 3, 4), Redaction.Element(find)],
            "a locator");

        Assert.Equal(
            $$"""{"style":"blur","color":"{{look.Color}}","selectors":[".email"],"patterns":[{{System.Text.Json.JsonSerializer.Serialize(RedactLook.Presets["email"])}},"secret"],"areas":[{"x":1,"y":2,"width":3,"height":4}]}""",
            PageRedactions.ToJson(settings));
        Assert.Same(find, Assert.Single(elements));
    }

    /// <summary>
    /// Why: an AutomationId belongs to a desktop window. In a browser story it would cover nothing,
    /// so it is refused with the ways a browser story can cover something.
    /// </summary>
    [Fact]
    public void A_desktop_cover_in_a_browser_story_is_refused()
    {
        var thrown = Assert.Throws<CuelineException>(
            () => PageRedactions.Split(RedactLook.Default, [Redaction.AutomationId("password")], "a locator"));

        Assert.Contains("Use a locator, a selector", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Names_every_pattern_the_page_cannot_read()
    {
        var failure = PageRedactions.Unreadable(["(?i)secret", "(?<x>a)"]);

        Assert.Contains("\"(?i)secret\", \"(?<x>a)\"", failure.Message, StringComparison.Ordinal);
        Assert.Contains("JavaScript", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, null, null, "the default line")]
    [InlineData("admin", null, null, "line \"admin\"")]
    [InlineData("admin", 2, "short", "line \"admin\", 2 [CuelineSetting](s), variant \"short\"")]
    [InlineData(null, 0, null, "the default line")]
    public void A_scope_says_which_layers_it_lays(string? line, int? settings, string? variant, string said)
    {
        var scope = new Cueline.Artifacts.ConfigScope(
            line,
            settings is { } count ? Enumerable.Range(0, count).ToDictionary(i => $"k{i}", i => (string?)"v", StringComparer.Ordinal) : null,
            variant);

        Assert.Equal(said, scope.Describe());
    }
}

using System.Text.Json;

using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// What a story says about its own settings — [CuelineStory(Line = ...)] and [CuelineSetting] — read
/// without a browser and carried in steps.json to the command line.
/// </summary>
public sealed class StorySettingsTests
{
    [CuelineStory(Line = "admin")]
    [CuelineSetting("look.watermark.opacity", "0.4")]
    [CuelineSetting("look.highlight", "outline")]
    [CuelineSetting("look.outro", null)]
    private sealed class InALineWithSettings
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    private sealed class SaysNothing
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    [CuelineSetting("look.highlight", "outline")]
    [CuelineSetting("Look.Highlight", "dim")]
    private sealed class SetsItTwice
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    [CuelineSetting("look.higlight", "outline")]
    private sealed class Misspelt
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    [CuelineSetting("paths.cache", "elsewhere")]
    private sealed class SetsTheCache
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    /// <summary>
    /// Why: the line and the settings a story declares are what both halves of a run lay over
    /// cueline.json; reading has to carry them exactly — the settings sorted by key, because they land
    /// in a generated file compared byte for byte — and a story that declares nothing carries nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_line_and_the_settings_a_story_declares()
    {
        var story = StoryReader.Read(typeof(InALineWithSettings));

        Assert.Equal("admin", story.Line);
        Assert.Equal(["look.highlight", "look.outro", "look.watermark.opacity"], story.Settings.Keys);
        Assert.Equal("0.4", story.Settings["look.watermark.opacity"]);
        Assert.Null(story.Settings["look.outro"]);

        var plain = StoryReader.Read(typeof(SaysNothing));

        Assert.Null(plain.Line);
        Assert.Empty(plain.Settings);
    }

    /// <summary>
    /// Why: a misspelt or global key, or one set twice, has to stop the story when it is read — before
    /// anything is said or recorded — and not when a recorded film is cut with the setting ignored.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_a_setting_that_is_misspelt_global_or_set_twice()
    {
        Assert.Contains("twice", Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(SetsItTwice))).Message, StringComparison.Ordinal);

        var misspelt = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(Misspelt)));
        Assert.Contains("Did you mean \"look.highlight\"?", misspelt.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(Misspelt), misspelt.Message, StringComparison.Ordinal);

        Assert.Contains("cannot set it", Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(SetsTheCache))).Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the command line cuts from steps.json, not from the assembly, so the line and the settings
    /// have to travel in it — with null kept as null, the way a setting is switched off — and a story
    /// that declares neither must write the file exactly as before.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Steps_json_carries_the_line_and_the_settings_and_nothing_when_there_are_none()
    {
        var json = StepsFile.ToJson(StoryReader.Read(typeof(InALineWithSettings)));
        var read = JsonSerializer.Deserialize<StepsDocument>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        Assert.Equal("admin", read.Line);
        Assert.Equal("0.4", read.Settings!["look.watermark.opacity"]);
        Assert.True(read.Settings.ContainsKey("look.outro"));
        Assert.Null(read.Settings["look.outro"]);

        var plain = StepsFile.ToJson(StoryReader.Read(typeof(SaysNothing)));

        Assert.DoesNotContain("\"line\"", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("\"settings\"", plain, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a story in another language says its line and settings in stories.json, the same way; the
    /// fields are optional, so a stories.json written before them still reads.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Stories_json_may_carry_a_line_and_settings_and_still_reads_without_them()
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var old = JsonSerializer.Deserialize<StoriesDocument>("""{ "cueline": "0.1", "stories": [{ "slug": "a" }] }""", options)!;
        var now = JsonSerializer.Deserialize<StoriesDocument>(
            """{ "cueline": "0.1", "stories": [{ "slug": "a", "line": "admin", "settings": { "look.watermark": null } }] }""", options)!;

        Assert.Null(old.Stories[0].Line);
        Assert.Null(old.Stories[0].Settings);
        Assert.Equal("admin", now.Stories[0].Line);
        Assert.Null(now.Stories[0].Settings!["look.watermark"]);
    }
}

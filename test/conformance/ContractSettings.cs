using Cueline.Artifacts;

using Xunit;

namespace Cueline.Conformance;

public sealed partial class Contract
{
    [CuelineStory(Line = "admin")]
    [CuelineSetting("look.watermark.opacity", "0.4")]
    [CuelineSetting("look.outro", null)]
    private sealed class InALine
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    /// <summary>
    /// Why: no frozen case names a line or sets a setting, so a story that does is written here and its
    /// steps.json held to the schema — an SDK in another language writes "line" and "settings" from
    /// that schema, null values included, and the renderer has to read what it writes. The same for
    /// stories.json.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_with_a_line_and_settings_writes_files_that_follow_their_schemas()
    {
        Valid("steps.schema.json", StepsFile.ToJson(StoryReader.Read(typeof(InALine))), nameof(InALine));

        Valid("stories.schema.json", Json.ToText(new StoriesDocument(
            Json.FormatVersion,
            [new StoryEntry("a-story", 1, "A story", "admin", new Dictionary<string, string?> { ["look.outro"] = null, ["capture.width"] = "1280" })])),
            "StoriesDocument");
    }
}

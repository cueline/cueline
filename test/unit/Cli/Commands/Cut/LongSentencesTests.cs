using Cueline.Artifacts;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

public sealed class LongSentencesTests
{
    /// <summary>
    /// Why: a quarter of a minute of speech over one picture names things the viewer saw long ago or
    /// does not see yet. The render says which steps, so the story can be split before anyone watches
    /// it; a step that reveals on a word, and a clip that plays a video, are not one picture.
    /// </summary>
    [Fact]
    public void Says_which_steps_talk_too_long_over_one_picture()
    {
        var steps = new StepsDocument("1", "story", 0, 0, false, ["pl"], new Dictionary<string, string> { ["pl"] = "Story" },
        [
            new StepEntry(1, "action", null),
            new StepEntry(2, "action", null),
            new StepEntry(3, "action", null),
            new StepEntry(4, "clip", null, Clip: "promo.mp4"),
        ]);

        var voice = new VoiceDocument("1", "story", new Dictionary<string, VoiceLanguage>
        {
            ["pl"] = new("voice",
            [
                new VoiceStepEntry(1, 18_300, [new VoiceClip("1.mp3", 18_300)]),
                new VoiceStepEntry(2, 9_000, [new VoiceClip("2.mp3", 9_000)]),
                new VoiceStepEntry(3, 18_000, [new VoiceClip("3.mp3", 18_000)], new Dictionary<string, int> { ["next"] = 7_000 }),
                new VoiceStepEntry(4, 20_000, [new VoiceClip("4.mp3", 20_000)]),
            ]),
        }, new Dictionary<string, int>());

        var warning = Assert.Single(LongSentences.Warnings(steps, voice, StorySlug.Parse("story"), Language.Parse("pl")));

        Assert.Contains("step 1 talks for 18.3 s", warning, StringComparison.Ordinal);
        Assert.Empty(LongSentences.Warnings(steps, null, StorySlug.Parse("story"), Language.Parse("pl")));
        Assert.Empty(LongSentences.Warnings(steps, voice, StorySlug.Parse("story"), Language.Parse("en")));
    }
}

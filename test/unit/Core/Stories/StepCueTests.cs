namespace Cueline.Tests;

/// <summary>A refused <see cref="Step.Cue"/> leaves the step as it was: no language without lines.</summary>
public sealed class StepCueTests
{
    [Fact]
    public void Refuses_a_cue_with_nothing_to_say()
    {
        var step = Step.Still();

        Assert.Throws<ArgumentException>(() => step.Cue("en"));
        Assert.Empty(step.Languages);
    }

    [Fact]
    public void Leaves_the_step_unchanged_when_a_paragraph_is_empty()
    {
        var step = Step.Still().Cue("pl", "Jeden.");

        Assert.Throws<ArgumentException>(() => step.Cue("en", "One.", " "));
        Assert.Equal(["pl"], step.Languages);
        Assert.Empty(step.CuesFor("en"));
    }

    [CuelineStory(Title = "  How to add a customer  ", Description = "  Adds one.  ", Since = " 2.0 ", Line = " beginners ")]
    private sealed class Padded
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.")];
    }

    [Fact]
    public void Reads_what_a_story_declares_trimmed()
    {
        var story = StoryReader.Read(typeof(Padded));

        Assert.Equal(("How to add a customer", "Adds one.", "2.0", "beginners"), (story.Title, story.Description, story.Since, story.Line));
    }
}

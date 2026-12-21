namespace Cueline.Tests;

/// <summary>
/// A story is read once with no browser at all, so that the narration can be synthesised before
/// a frame is recorded. A story that splices in a part of another story <b>names its stage</b> while
/// doing so, which is what the stand-in exists for.
/// </summary>
public sealed class UnderstudyTests
{
    [Fact]
    public void Reads_a_story_that_names_its_stage_while_building_its_steps()
    {
        var story = StoryReader.Read(typeof(SplicesAPart));

        Assert.Equal([null, 1], story.Steps.Select(s => s.Number));
    }

    /// <summary>
    /// The line stays exactly where it was: building a page object costs nothing, and touching the
    /// page is what cannot work yet. Moved any later, this would fail during the recording instead —
    /// after the speech had been paid for.
    /// </summary>
    [Fact]
    public void Still_refuses_a_story_that_touches_the_page_while_it_is_being_read()
    {
        var thrown = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(TouchesThePage)));

        Assert.IsType<CuelineException>(thrown.InnerException);
        Assert.Contains("There is no browser yet", thrown.InnerException!.Message);
    }

    /// <summary>The same object throughout, so a page object may keep it. See the stand-in.</summary>
    [Fact]
    public void Hands_out_one_stage_for_the_whole_run()
    {
        var run = new PlaywrightRun(typeof(SplicesAPart));

        Assert.Same(run.Stage, run.Stage);
    }

    /// <summary>A part: steps written once, named from more than one story.</summary>
    private static class Greeting
    {
        internal static IEnumerable<Step> Steps(IPlaywrightStage stage) =>
            [Step.Do(() => stage.Page.GoBackAsync())];
    }

    /// <summary>
    /// What an adapter does, in miniature: a run built with no browser, a stage taken from it, and
    /// a story that mentions that stage in the body of <c>Story()</c>.
    /// </summary>
    private sealed class SplicesAPart
    {
        private readonly PlaywrightRun run = new(typeof(SplicesAPart));

        private IEnumerable<Step> Story() =>
        [
            Step.OffCamera(Greeting.Steps(run.Stage)),
            Step.Do(() => Task.CompletedTask).Cue("en", "Now the film itself."),
        ];
    }

    private sealed class TouchesThePage
    {
        private readonly PlaywrightRun run = new(typeof(TouchesThePage));

        private IEnumerable<Step> Story() =>
            [Step.Do(() => Task.CompletedTask).Cue("en", run.Stage.Page.Url)];
    }
}

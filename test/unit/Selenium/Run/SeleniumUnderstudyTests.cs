using Cueline.Selenium;

namespace Cueline.Tests;

/// <summary>
/// The Selenium side of <see cref="UnderstudyTests"/>: a story is read once with no browser, and a story
/// that splices in a part of another names its stage while doing so.
/// </summary>
public sealed class SeleniumUnderstudyTests
{
    /// <summary>Why: naming the stage while the story is read costs nothing and must work as it does on Playwright.</summary>
    [Fact]
    public void Reads_a_story_that_names_its_stage_while_building_its_steps()
    {
        var story = StoryReader.Read(typeof(SplicesAPart));

        Assert.Equal([null, 1], story.Steps.Select(s => s.Number));
    }

    /// <summary>
    /// Why: touching the browser while the story is read must fail then, not during the recording after
    /// the speech was paid for.
    /// </summary>
    [Fact]
    public void Still_refuses_a_story_that_touches_the_browser_while_it_is_being_read()
    {
        var thrown = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(TouchesTheBrowser)));

        Assert.IsType<CuelineException>(thrown.InnerException);
        Assert.Contains("no browser yet", thrown.InnerException!.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: the same object throughout, so a page object may keep it.</summary>
    [Fact]
    public void Hands_out_one_stage_for_the_whole_run()
    {
        var run = new SeleniumRun(typeof(SplicesAPart));

        Assert.Same(run.Stage, run.Stage);
    }

    /// <summary>A part: steps written once, named from more than one story.</summary>
    private static class Greeting
    {
        internal static IEnumerable<Step> Steps(ISeleniumStage stage) =>
            [Step.Do(() => stage.Driver.Navigate().BackAsync())];
    }

    private sealed class SplicesAPart
    {
        private readonly SeleniumRun run = new(typeof(SplicesAPart));

        private IEnumerable<Step> Story() =>
        [
            Step.OffCamera(Greeting.Steps(run.Stage)),
            Step.Do(() => Task.CompletedTask).Cue("en", "Now the film itself."),
        ];
    }

    private sealed class TouchesTheBrowser
    {
        private readonly SeleniumRun run = new(typeof(TouchesTheBrowser));

        private IEnumerable<Step> Story() =>
            [Step.Do(() => Task.CompletedTask).Cue("en", run.Stage.Driver.Url)];
    }
}

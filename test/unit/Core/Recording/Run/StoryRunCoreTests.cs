namespace Cueline.Tests;

/// <summary>
/// What every engine's run decides the same way: when it may open, what it may play on, the pace it
/// plays at, and when a failure is written down.
/// </summary>
[Collection(RunVariablesCollection.Name)]
public sealed class StoryRunCoreTests
{
    /// <summary>
    /// Why: a second open would leave the first browser running with nobody to close it, and its
    /// video unfinished.
    /// </summary>
    [Fact]
    public void A_run_opens_once()
    {
        StoryRunCore.RefuseSecondOpen(opened: false);

        var thrown = Assert.Throws<CuelineException>(() => StoryRunCore.RefuseSecondOpen(opened: true));

        Assert.Contains("already open", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a run that has its own session and then plays on another would leave that session open
    /// and play somewhere nobody is filming.
    /// </summary>
    [Fact]
    public void A_run_with_a_session_of_its_own_becomes_nobodys_episode()
    {
        var run = new Run();

        Assert.Throws<CuelineException>(() => StoryRunCore.RefuseHost(run, new Run(), r => r.Host, opened: true));
    }

    [Fact]
    public void A_host_that_plays_on_the_run_closes_a_ring()
    {
        var run = new Run();
        var middle = new Run { Host = run };
        var top = new Run { Host = middle };

        Assert.Throws<CuelineException>(() => StoryRunCore.RefuseHost(run, run, r => r.Host, opened: false));
        Assert.Throws<CuelineException>(() => StoryRunCore.RefuseHost(run, middle, r => r.Host, opened: false));
        Assert.Throws<CuelineException>(() => StoryRunCore.RefuseHost(run, top, r => r.Host, opened: false));

        StoryRunCore.RefuseHost(run, new Run { Host = new Run() }, r => r.Host, opened: false);
    }

    [Fact]
    public void A_plain_test_run_goes_as_fast_as_the_application_bears()
    {
        using var _ = RunVariables.Plain();

        Assert.Equal(Tempo.Fast, StoryRunCore.TempoFor(Tempo.Human));
    }

    [Fact]
    public void A_filmed_or_measured_run_keeps_the_pace_the_story_asked_for()
    {
        using (RunVariables.Record())
            Assert.Equal(Tempo.Human, StoryRunCore.TempoFor(Tempo.Human));

        using (RunVariables.Measure())
            Assert.Equal(Tempo.Human, StoryRunCore.TempoFor(Tempo.Human));
    }

    [Fact]
    public void A_frames_only_run_is_drawn_but_hurried()
    {
        using var _ = RunVariables.Frames();

        Assert.Equal(StoryRunCore.FramesTempo, StoryRunCore.TempoFor(Tempo.Human));
        Assert.Equal(TimeSpan.FromMilliseconds(1), StoryRunCore.FramesTempo.CursorTravel);
    }

    /// <summary>
    /// Why: failure.json is for the command line waiting on the run. A plain test, an episode (its host
    /// reports) and a cancelled run have nobody to read it.
    /// </summary>
    [Fact]
    public void Writes_down_a_failure_only_where_someone_reads_it()
    {
        var failed = new InvalidOperationException("broken");

        using (RunVariables.Plain())
            Assert.False(StoryRunCore.ReportsFailureOf(failed, isEpisode: false));

        using (RunVariables.Record())
        {
            Assert.True(StoryRunCore.ReportsFailureOf(failed, isEpisode: false));
            Assert.False(StoryRunCore.ReportsFailureOf(failed, isEpisode: true));
            Assert.False(StoryRunCore.ReportsFailureOf(new OperationCanceledException(), isEpisode: false));
        }
    }

    [Fact]
    public void Only_a_frames_only_run_that_is_not_an_episode_photographs_its_steps()
    {
        var core = new StoryRunCore(typeof(AStory));
        Func<int, IReadOnlyList<Mark>, Task<StepStill>> still = (_, _) => throw new InvalidOperationException();

        using (RunVariables.Frames())
        {
            Assert.Same(still, core.PlayOptionsFor(isEpisode: false, still).TakeStill);
            Assert.Null(core.PlayOptionsFor(isEpisode: true, still).TakeStill);
        }

        using (RunVariables.Record())
            Assert.Null(core.PlayOptionsFor(isEpisode: false, still).TakeStill);
    }

    private sealed class AStory
    {
        private IEnumerable<Step> Story() => [Step.Do(() => Task.CompletedTask).Cue("en", "A step.")];
    }

    private sealed class Run
    {
        public Run? Host { get; init; }
    }
}

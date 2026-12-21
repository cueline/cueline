namespace Cueline.Tests;

/// <summary>
/// One run walking through several stories on one browser: each of the others becomes an episode,
/// playing on the host's page instead of opening its own.
/// </summary>
public sealed class EpisodeTests
{
    [Fact]
    public void A_run_is_not_an_episode_until_it_is_given_a_host()
    {
        var host = new PlaywrightRun(typeof(Host));
        var episode = new PlaywrightRun(typeof(Guest));

        Assert.False(episode.IsEpisode);

        episode.PlayOn(host);

        Assert.True(episode.IsEpisode);
        Assert.False(host.IsEpisode);
    }

    /// <summary>
    /// An episode that opened a browser of its own would play on a page nobody signed in to, and
    /// the host would carry on without the state the episode was there to create.
    /// </summary>
    [Fact]
    public async Task An_episode_opens_no_browser_of_its_own()
    {
        var episode = new PlaywrightRun(typeof(Guest));
        episode.PlayOn(new PlaywrightRun(typeof(Host)));

        var thrown = await Assert.ThrowsAsync<CuelineException>(() => episode.OpenAsync());

        Assert.Contains("host's browser", thrown.Message);
    }

    [Fact]
    public void A_run_cannot_be_its_own_episode()
    {
        var run = new PlaywrightRun(typeof(Host));

        Assert.Throws<CuelineException>(() => run.PlayOn(run));
    }

    /// <summary>
    /// Why: runs that play on each other in a ring have no browser between them — asking for the page
    /// would go round the ring until the stack ran out. The loop is refused where it is made.
    /// </summary>
    [Fact]
    public void Runs_cannot_play_on_each_other_in_a_ring()
    {
        var first = new PlaywrightRun(typeof(Host));
        var second = new PlaywrightRun(typeof(Guest));
        var third = new PlaywrightRun(typeof(Guest));

        second.PlayOn(first);
        third.PlayOn(second);

        Assert.Throws<CuelineException>(() => first.PlayOn(second));
        Assert.Throws<CuelineException>(() => first.PlayOn(third));
        Assert.False(first.IsEpisode);
    }

    /// <summary>
    /// The host's story is read without a browser, like any other, and building an episode inside
    /// it is part of that reading: the guest's steps join the host's, numbered as if written there.
    /// </summary>
    [Fact]
    public void Reads_a_story_that_plays_another_as_an_episode()
    {
        var story = StoryReader.Read(typeof(Host));

        Assert.Equal([1, 2, 3], story.Steps.Select(s => s.Number));
    }

    /// <summary>What an adapter's Episode&lt;TStory&gt;() does, in miniature.</summary>
    private sealed class Host
    {
        private readonly PlaywrightRun run = new(typeof(Host));

        private IEnumerable<Step> Story()
        {
            var guest = new Guest();
            guest.Run.PlayOn(run);

            return
            [
                Step.Do(() => Task.CompletedTask).Cue("en", "The host's own step."),
                .. guest.Story(),
            ];
        }
    }

    private sealed class Guest
    {
        internal PlaywrightRun Run { get; } = new(typeof(Guest));

        internal IEnumerable<Step> Story() =>
        [
            Step.Do(() => Run.Stage.Page.GoBackAsync()).Cue("en", "A step of the guest."),
            Step.Do(() => Task.CompletedTask).Cue("en", "And another."),
        ];
    }
}

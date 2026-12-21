using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>Episodes on a desktop — one story's steps on another's application — checked without a desktop.</summary>
public sealed class DesktopEpisodeTests
{
    /// <summary>
    /// Why: an episode plays on its host's application; one that opened its own would start a second
    /// copy of the application under the host's film.
    /// </summary>
    [Fact]
    public async Task An_episode_opens_no_application_of_its_own()
    {
        var host = new DesktopRun(typeof(DesktopEpisodeTests));
        var episode = new DesktopRun(typeof(DesktopEpisodeTests), new DesktopOptions { Launch = "app.exe" });

        Assert.False(episode.IsEpisode);

        episode.PlayOn(host);

        Assert.True(episode.IsEpisode);
        Assert.False(host.IsEpisode);

        var refused = await Assert.ThrowsAsync<CuelineException>(() => episode.OpenAsync());
        Assert.Contains("host", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a run that is its own host would ask itself for its application forever.</summary>
    [Fact]
    public void A_run_cannot_be_its_own_episode()
    {
        var run = new DesktopRun(typeof(DesktopEpisodeTests));

        Assert.Throws<CuelineException>(() => run.PlayOn(run));
        Assert.Throws<ArgumentNullException>(() => run.PlayOn(null!));
    }

    /// <summary>
    /// Why: before the host's application is open, an episode's stage has nothing to give — and says
    /// what that usually means, as the host's own stage does.
    /// </summary>
    [Fact]
    public void An_episode_s_stage_is_the_host_s()
    {
        var host = new DesktopRun(typeof(DesktopEpisodeTests));
        var episode = new DesktopRun(typeof(DesktopEpisodeTests));

        episode.PlayOn(host);

        var error = Assert.Throws<CuelineException>(() => episode.Stage.Window);
        Assert.Contains("not open yet", error.Message, StringComparison.Ordinal);
    }

    private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Nothing.")];
}

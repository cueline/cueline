namespace Cueline.Tests;

/// <summary>
/// What a story class can ask of its base while it is being read, with no browser: its slug, language,
/// working folder and options, whether it is an episode, and another story's steps as an episode.
/// </summary>
public sealed class StoryTestMembersTests
{
    /// <summary>A story on no test framework at all: the base every adapter derives from, with a Playwright run.</summary>
    private abstract class Bare() : StoryTest<PlaywrightOptions, IPlaywrightStage>(story => new PlaywrightRun(story));

    private sealed class Guest : Bare
    {
        protected override IEnumerable<Step> Story() => [Step.Still().Cue("en", "The guest's own step.")];
    }

    private sealed class Host : Bare
    {
        public (string Slug, string Language, string Artifacts, bool Episode, string? Url) Seen
            => (Slug, Language, Artifacts, IsEpisode, Options.Url);

        public IEnumerable<Step> Guests() => Episode<Guest>();

        protected override PlaywrightOptions Options => new() { Url = "about:blank" };

        protected override IEnumerable<Step> Story() => [Step.Still().Cue("en", "The host's step.")];
    }

    /// <summary>
    /// Why: a story names its files and its language from these while it is read — before any browser
    /// exists — so they must answer without one: the slug from the class name, the project's first
    /// language, the working folder under the slug, and the story's own options.
    /// </summary>
    [Fact]
    public void A_story_knows_its_name_language_folder_and_options_without_a_browser()
    {
        var seen = new Host().Seen;

        Assert.Equal("host", seen.Slug);
        Assert.False(string.IsNullOrWhiteSpace(seen.Language));
        Assert.EndsWith("host", seen.Artifacts.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.Ordinal);
        Assert.False(seen.Episode);
        Assert.Equal("about:blank", seen.Url);
    }

    /// <summary>
    /// Why: Episode&lt;T&gt;() hands another story's steps to this one without changing that story; its
    /// setting-up comes first, off camera, and its own steps follow, read without a browser.
    /// </summary>
    [Fact]
    public void Another_story_comes_in_as_an_episode_with_its_setting_up_first()
    {
        var steps = new Host().Guests().ToList();

        Assert.Equal([StepKind.OffCamera, StepKind.Still], steps.Select(s => s.Kind));
    }
}

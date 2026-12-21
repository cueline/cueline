using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// What a story says about itself beyond what Cueline understands. None of it is read here — the
/// point is that it arrives at the other end unchanged, so that whatever publishes the films can
/// sort them without Cueline having to know what a category is.
/// </summary>
public sealed class MetaTests
{
    [CuelineMeta("category", "customers")]
    [CuelineMeta("audience", "designer")]
    private sealed class ToldAboutItself
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    private sealed class SaysNothing
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    [CuelineMeta("category", "customers")]
    [CuelineMeta("category", "projects")]
    private sealed class SaysItTwice
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    [Fact]
    public void Carries_whatever_the_story_says_about_itself()
    {
        var meta = StoryReader.Read(typeof(ToldAboutItself)).Meta;

        Assert.Equal("customers", meta["category"]);
        Assert.Equal("designer", meta["audience"]);
    }

    /// <summary>
    /// Sorted, because this ends up in a generated file that three operating systems compare byte
    /// for byte — and reflection promises no order at all.
    /// </summary>
    [Fact]
    public void Puts_them_in_an_order_that_does_not_depend_on_the_machine()
        => Assert.Equal(["audience", "category"], StoryReader.Read(typeof(ToldAboutItself)).Meta.Keys);

    [Fact]
    public void Says_nothing_for_a_story_that_says_nothing()
        => Assert.Empty(StoryReader.Read(typeof(SaysNothing)).Meta);

    /// <summary>
    /// A name means one thing about a story. Two answers to it is a mistake, and the one that would
    /// silently win depends on the order reflection happens to hand them back in.
    /// </summary>
    [Fact]
    public void Refuses_a_story_that_says_the_same_thing_twice()
    {
        var error = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(SaysItTwice)));

        Assert.Contains("twice", error.Message);
    }

    [Fact]
    public void Refuses_a_name_that_says_nothing()
        => Assert.Throws<ArgumentException>(() => new CuelineMetaAttribute("  ", "value"));

    /// <summary>
    /// It reaches the file the renderer reads, which is the whole point — and is absent when there
    /// is nothing to say, rather than present and empty.
    /// </summary>
    [Fact]
    public void Reaches_the_file_the_renderer_reads()
    {
        Assert.Contains("\"category\": \"customers\"", StepsFile.ToJson(StoryReader.Read(typeof(ToldAboutItself))));
        Assert.DoesNotContain("\"meta\"", StepsFile.ToJson(StoryReader.Read(typeof(SaysNothing))));
    }
}

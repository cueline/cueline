namespace Cueline.Tests;

public sealed class StoryReaderTests
{
    [Fact]
    public void Numbers_steps_by_position_and_skips_off_camera_work()
    {
        var story = StoryReader.Read(typeof(HowToAddACustomer));

        Assert.Equal([1, 2, null, 3], story.Steps.Select(s => s.Number));
    }

    [Fact]
    public void Derives_the_slug_from_the_class_name()
        => Assert.Equal("how-to-add-a-customer", StoryReader.Read(typeof(HowToAddACustomer)).Slug);

    [Fact]
    public void Takes_the_title_from_the_first_chapter_in_that_language()
    {
        var story = StoryReader.Read(typeof(HowToAddACustomer));

        Assert.Equal("How to add a customer", story.TitleFor("en"));
        Assert.Equal("Jak dodać klienta", story.TitleFor("pl"));
    }

    /// <summary>A language with no chapter anywhere falls back rather than inventing a title.</summary>
    [Fact]
    public void Falls_back_to_the_slug_when_no_chapter_opens_in_that_language()
        => Assert.Equal("how-to-add-a-customer", StoryReader.Read(typeof(HowToAddACustomer)).TitleFor("de"));

    [Fact]
    public void Lists_languages_in_the_order_they_first_appear()
        => Assert.Equal(["en", "pl"], StoryReader.Read(typeof(HowToAddACustomer)).Languages);

    /// <summary>
    /// The whole point of reading: the lambdas are collected, never run. If any of them had been
    /// invoked, this story would have thrown.
    /// </summary>
    [Fact]
    public void Never_runs_a_step()
    {
        var story = StoryReader.Read(typeof(ExplodesIfPlayed));

        Assert.Equal(2, story.Steps.Count);
    }

    [Fact]
    public void Says_what_is_wrong_when_the_story_body_touches_the_page()
    {
        var error = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(TouchesThePageTooEarly)));

        Assert.Contains("inside an action lambda", error.Message);
        Assert.IsType<NullReferenceException>(error.InnerException);
    }

    [Fact]
    public void Finds_a_story_written_on_someone_elses_base_class()
        => Assert.Equal(2, StoryReader.Read(typeof(InheritsItsStory)).Steps.Count);

    [Fact]
    public void Refuses_to_cut_more_of_the_film_than_exists()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => StoryReader.Read(typeof(CutsTooMuch)));

        Assert.Contains("it only has 1", error.Message);
    }

    [Fact]
    public void Is_not_a_story_without_the_method()
        => Assert.False(StoryReader.Describes(typeof(SlugTests)));

    // --- material ------------------------------------------------------------------------------

    private sealed class ExplodesIfPlayed
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Do(() => throw new InvalidOperationException("A step ran during a read.")),
            Step.OffCamera(() => throw new InvalidOperationException("Off-camera work ran during a read.")),
        ];
    }

    private sealed class TouchesThePageTooEarly
    {
        // Stands in for a page object: present as a field, null until a browser exists.
        private readonly string? page = null;

        private IEnumerable<Step> Story() =>
        [
            Step.Do(() => Task.CompletedTask).Cue("en", page!.ToString()),
        ];
    }

    private abstract class SomeoneElsesBase
    {
        private protected IEnumerable<Step> Story() =>
        [
            Step.Do(() => Task.CompletedTask).Cue("en", "One."),
            Step.Do(() => Task.CompletedTask).Cue("en", "Two."),
        ];
    }

    private sealed class InheritsItsStory : SomeoneElsesBase;

    [CuelineStory(SkipUntilStep = 4)]
    private sealed class CutsTooMuch
    {
        private IEnumerable<Step> Story() => [Step.Do(() => Task.CompletedTask)];
    }
}

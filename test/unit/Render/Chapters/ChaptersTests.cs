using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The chapters written into the film file. Read as data rather than from a film, because the
/// mistakes are about which moment a title is pinned to — and a film with a chapter in the wrong
/// place plays perfectly well.
/// </summary>
public sealed class ChaptersTests
{
    [Fact]
    public void Starts_a_chapter_where_its_step_starts_to_speak()
    {
        var chapters = Chapters.For(Plan(), Story(), "en");

        Assert.Equal([new FilmChapter("Intro", 0), new FilmChapter("Step 1", 9000)], chapters);
    }

    /// <summary>A player counts the stretch before the first chapter as no chapter at all.</summary>
    [Fact]
    public void Opens_the_first_chapter_at_the_very_start_of_the_film()
        => Assert.Equal(0, Chapters.For(Plan(firstClipAtMs: 2500), Story(), "en")[0].StartMs);

    [Fact]
    public void Leaves_out_steps_that_open_no_chapter_and_languages_that_have_none()
    {
        Assert.Equal(2, Chapters.For(Plan(), Story(), "en").Count);
        Assert.Empty(Chapters.For(Plan(), Story(), "pl"));
    }

    [Fact]
    public void Ends_each_chapter_where_the_next_begins_and_the_last_with_the_film()
    {
        var file = Chapters.Metadata([new FilmChapter("Intro", 0), new FilmChapter("Step 1", 9000)], 20000);

        Assert.StartsWith(";FFMETADATA1", file);
        Assert.Contains("START=0\nEND=9000\ntitle=Intro", file);
        Assert.Contains("START=9000\nEND=20000\ntitle=Step 1", file);
    }

    [Fact]
    public void Takes_the_characters_the_format_gives_a_meaning_to_literally()
        => Assert.Contains(@"title=A \= B\; C \# D", Chapters.Metadata([new FilmChapter("A = B; C # D", 0)], 1000));

    private static FilmPlan Plan(int firstClipAtMs = 0) => new(
        [new FilmSegment(1, 0, 20000)],
        [
            new PlacedClip(1, "1.mp3", firstClipAtMs, 3000, "Welcome."),
            new PlacedClip(2, "2.mp3", 4000, 3000, "More."),
            new PlacedClip(3, "3.mp3", 9000, 3000, "The first step."),
        ],
        [new StepFrame(1, 1000), new StepFrame(2, 5000), new StepFrame(3, 10000)],
        20000);

    private static StepsDocument Story() => new(
        Json.FormatVersion,
        "a-story",
        0,
        0,
        false,
        ["en", "pl"],
        new Dictionary<string, string>(),
        [
            new StepEntry(1, "still", new Dictionary<string, LineEntry> { ["en"] = new("Intro", ["Welcome."]) }),
            new StepEntry(2, "still", new Dictionary<string, LineEntry> { ["en"] = new(null, ["More."]) }),
            new StepEntry(null, "offCamera", null),
            new StepEntry(3, "action", new Dictionary<string, LineEntry> { ["en"] = new("Step 1", ["The first step."]) }),
        ]);
}

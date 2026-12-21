using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>The checks a cut makes of its film, as far as they are decided without ffmpeg: the slate check asked for, and what is said of a film that jerks.</summary>
public sealed class CutChecksTests
{
    /// <summary>
    /// Why: a project that says nothing gets the safe check — a film with the clapperboard in it fails —
    /// and the value is read as people write it, whatever its case or spaces.
    /// </summary>
    [Theory]
    [InlineData(null, "fail")]
    [InlineData("", "fail")]
    [InlineData("  ", "fail")]
    [InlineData(" Warn ", "warn")]
    [InlineData("OFF", "off")]
    public void The_slate_check_is_fail_unless_the_project_says_otherwise(string? asked, string mode)
        => Assert.Equal(mode, Cut.SlateCheckMode(asked));

    /// <summary>
    /// Why: a misspelt value is refused before anything is cut, quoting what was written and what it
    /// can be — found after a long encode, it would waste the encode.
    /// </summary>
    [Fact]
    public void A_misspelt_slate_check_is_refused_with_what_it_can_be()
    {
        var error = Assert.Throws<RenderException>(() => Cut.SlateCheckMode("warning"));

        Assert.Equal("\"encoding.slateCheck\" is \"warning\" in cueline.json; it can be \"fail\", \"warn\" or \"off\".", error.Message);
    }

    /// <summary>
    /// Why: a film that both stutters and freezes has two causes with two remedies, and both are said,
    /// each with where it happens, in one paragraph naming the film.
    /// </summary>
    [Fact]
    public void A_film_that_stutters_and_freezes_is_told_both_with_where()
    {
        var report = new SmoothnessReport(100, 80, [new Stutter(61_000, 62_500, 4, 2)], [new Freeze(3_200, 450)]);

        var said = Cut.SmoothnessProblem(report, StorySlug.Parse("a-story"), Language.Parse("pt-BR"));

        Assert.StartsWith("The film of 'a-story' [pt-BR] does not run smoothly: frames repeat on a beat — every 2nd frame at 01:01.0–01:02.5 (4 repeats).", said, StringComparison.Ordinal);
        Assert.Contains("; the picture freezes in the middle of motion at 00:03.2 (450 ms).", said, StringComparison.Ordinal);
        Assert.EndsWith("record it again on a less busy machine.", said, StringComparison.Ordinal);
    }

    /// <summary>Why: the beat a film stutters on is said in plain English — the 21st frame, not the "21th".</summary>
    [Theory]
    [InlineData(1, "1st")]
    [InlineData(2, "2nd")]
    [InlineData(3, "3rd")]
    [InlineData(4, "4th")]
    [InlineData(11, "11th")]
    [InlineData(12, "12th")]
    [InlineData(13, "13th")]
    [InlineData(21, "21st")]
    [InlineData(22, "22nd")]
    [InlineData(23, "23rd")]
    [InlineData(111, "111th")]
    public void The_beat_of_a_stutter_is_said_as_an_english_ordinal(int every, string said)
    {
        var report = new SmoothnessReport(100, 80, [new Stutter(61_000, 62_500, 4, every)], []);

        Assert.Contains($"every {said} frame", Cut.SmoothnessProblem(report, StorySlug.Parse("a-story"), Language.Parse("en")), StringComparison.Ordinal);
    }
}

using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>The words a cue marks with <c>[[at:name|words]]</c>, read the same by the story checks and the renderer.</summary>
public sealed class WordMarksTests
{
    [Fact]
    public void Reads_every_mark_in_order_with_its_name_and_words()
        => Assert.Equal(
            [("save", "Save"), (string.Empty, "Cancel")],
            WordMarks.Read("Press [[at:save|Save]], or [[at:Cancel]] to leave."));

    [Fact]
    public void Reads_a_pronunciation_token_inside_a_mark()
        => Assert.Equal([("brand", "[[app]]")], WordMarks.Read("Open [[at:brand|[[app]]]] now."));

    [Fact]
    public void Reads_nothing_from_a_cue_without_marks()
    {
        Assert.Empty(WordMarks.Read("Press [[lang:en-US|Save]]."));
        Assert.False(WordMarks.Any("Press Save."));
    }

    [Fact]
    public void Trims_the_name_but_keeps_the_words_as_written()
        => Assert.Equal(("save", " Save "), WordMarks.Split(" save | Save "));

    [Theory]
    [InlineData("save", true)]
    [InlineData("zapisz-2_a", true)]
    [InlineData("zażółć", true)]
    [InlineData("two words", false)]
    [InlineData("", false)]
    public void Knows_a_name_from_anything_else(string name, bool valid)
        => Assert.Equal(valid, WordMarks.IsName(name));
}

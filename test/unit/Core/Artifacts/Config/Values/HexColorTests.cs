using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>The one reader of colours as <c>cueline.json</c> writes them, shared by the wizard, the MCP tools and the cards.</summary>
public sealed class HexColorTests
{
    /// <summary>
    /// Why: the wizard and the MCP tools take a colour only as the file keeps it — <c>#</c> and three or
    /// six hex digits — so an answer without the <c>#</c>, or with spaces inside, is asked again.
    /// </summary>
    [Theory]
    [InlineData("#fff", true)]
    [InlineData("#0A66ff", true)]
    [InlineData("fff", false)]
    [InlineData("#ffff", false)]
    [InlineData("# ff", false)]
    [InlineData("#ggg", false)]
    [InlineData(" #fff", false)]
    [InlineData("##abc", false)]
    [InlineData("", false)]
    public void IsWritten_takes_only_the_form_the_file_keeps(string color, bool expected)
        => Assert.Equal(expected, HexColor.IsWritten(color));

    /// <summary>
    /// Why: a space after the <c>#</c> is not a colour; read as one, "# abcde" drew <c>#0abcde</c> and
    /// "# ab" <c>#00aabb</c>, colours nobody chose.
    /// </summary>
    [Theory]
    [InlineData("# abcde")]
    [InlineData("# ab")]
    [InlineData("#abc de")]
    [InlineData("#+abcde")]
    [InlineData("##abc")]
    [InlineData("##aabbcc")]
    public void Digits_refuse_anything_but_hex_digits(string color)
    {
        Assert.Null(HexColor.Digits(color));
        Assert.Null(HexColor.Rgb(color));
    }

    /// <summary>Why: the forms the file and the cards have always read stay read, in lower case.</summary>
    [Theory]
    [InlineData("#0A66FF", "0a66ff")]
    [InlineData(" #fff ", "ffffff")]
    [InlineData("abc", "aabbcc")]
    public void Digits_read_a_colour_with_or_without_its_hash(string color, string expected)
        => Assert.Equal(expected, HexColor.Digits(color));

    /// <summary>Why: dark type on a light card and light on a dark one hangs on this number, as before.</summary>
    [Theory]
    [InlineData("#000000", 0)]
    [InlineData("#ffffff", 255)]
    [InlineData("ff0000", 76.245)]
    public void Luminance_weighs_red_green_and_blue(string color, double expected)
        => Assert.Equal(expected, HexColor.Luminance(color), precision: 3);

    /// <summary>Why: a brand colour that is not a colour must stop the card, not be drawn as black.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("##000")]
    [InlineData("navy")]
    public void Luminance_refuses_what_is_not_a_colour(string color)
        => Assert.Throws<ArgumentException>(() => HexColor.Luminance(color));

    /// <summary>Why: the cards draw each channel as read; red and blue swapped would still look like a colour.</summary>
    [Fact]
    public void Rgb_reads_each_channel_in_order()
        => Assert.Equal(((byte)0x0a, (byte)0x66, (byte)0xff), HexColor.Rgb("#0A66FF"));

    /// <summary>Why: a wrong colour is reported against the setting it was read from.</summary>
    [Fact]
    public void Required_names_the_setting_of_a_colour_that_is_not_one()
    {
        var error = Assert.Throws<CuelineException>(() => HexColor.Required("navy", "look.outline.color"));

        Assert.Contains("\"look.outline.color\" is \"navy\"", error.Message);
    }

    [Fact]
    public void Css_writes_six_lower_case_digits()
        => Assert.Equal("#0a66ff", HexColor.Css(0x0A, 0x66, 0xFF));
}

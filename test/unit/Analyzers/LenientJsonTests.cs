extern alias analyzers;

using LenientJson = analyzers::Cueline.Analyzers.LenientJson;

namespace Cueline.Tests;

/// <summary>
/// The analyzer's own JSON reader, through the strings it reads: what a backslash stands for, and what
/// it says about one that stands for nothing.
/// </summary>
public sealed class LenientJsonTests
{
    [Theory]
    [InlineData("\"a\\\"b\"", "a\"b")]
    [InlineData("\"a\\\\b\"", "a\\b")]
    [InlineData("\"a\\/b\"", "a/b")]
    [InlineData("\"a\\bb\"", "a\bb")]
    [InlineData("\"a\\fb\"", "a\fb")]
    [InlineData("\"a\\nb\"", "a\nb")]
    [InlineData("\"a\\rb\"", "a\rb")]
    [InlineData("\"a\\tb\"", "a\tb")]
    [InlineData("\"\\u0041\\u00e9\\u00E9\"", "Aéé")]
    [InlineData("\"\\n\\t\\\\\"", "\n\t\\")]
    public void A_backslash_stands_for_the_character_it_names(string json, string expected)
        => Assert.Equal(expected, LenientJson.Parse(json));

    [Fact]
    public void An_escape_in_a_property_name_is_read_the_same_way()
    {
        var map = Assert.IsType<Dictionary<string, object?>>(LenientJson.Parse("{ \"a\\tb\": 1 }"));

        Assert.Contains("a\tb", map.Keys);
    }

    /// <summary>
    /// Why: spaces are not hexadecimal digits; taken for some, a broken escape would be read as a letter.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("\"a\\u 41 \"")]
    [InlineData("\"a\\u  41\"")]
    public void Spaces_do_not_make_up_an_escape(string json)
        => Assert.Throws<FormatException>(() => LenientJson.Parse(json));

    [Theory]
    [InlineData("\"a\\x\"", "'\\x' is not an escape (line 1, column 4).")]
    [InlineData("\"a\\u12\"", "\\u is followed by four hexadecimal digits (line 1, column 5).")]
    [InlineData("\"a\\u12zz\"", "\\u is followed by four hexadecimal digits (line 1, column 5).")]
    [InlineData("\"a\\u 41 \"", "\\u is followed by four hexadecimal digits (line 1, column 5).")]
    [InlineData("\"a\\u  41\"", "\\u is followed by four hexadecimal digits (line 1, column 5).")]
    [InlineData("\"a\\u", "\\u is followed by four hexadecimal digits (line 1, column 5).")]
    [InlineData("\"a\\", "a string is not closed (line 1, column 4).")]
    [InlineData("\"a", "a string is not closed (line 1, column 3).")]
    public void A_backslash_that_stands_for_nothing_says_where_and_why(string json, string why)
    {
        var thrown = Assert.Throws<FormatException>(() => LenientJson.Parse(json));

        Assert.Equal(why, thrown.Message);
    }

    [Fact]
    public void TryParse_hands_the_reason_back_instead_of_throwing()
    {
        Assert.False(LenientJson.TryParse("\"\\q\"", out var value, out var why));
        Assert.Null(value);
        Assert.Equal("'\\q' is not an escape (line 1, column 3).", why);

        Assert.True(LenientJson.TryParse("\"\\n\"", out value, out why));
        Assert.Equal("\n", value);
        Assert.Equal(string.Empty, why);
    }
}

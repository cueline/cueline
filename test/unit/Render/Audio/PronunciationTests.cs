using Cueline.Render;

namespace Cueline.Tests;

public sealed class PronunciationTests
{
    private static readonly Pronunciation Brand = new(new Dictionary<string, IReadOnlyDictionary<string, string>>
    {
        ["app"] = new Dictionary<string, string> { ["default"] = "Zorbic", ["pl"] = "Zorbik" },
    });

    [Fact]
    public void Says_a_name_the_way_a_language_needs_to_hear_it()
        => Assert.Equal("Open Zorbik.", Brand.Expand("Open [[app]].", Language.Parse("pl")));

    [Fact]
    public void Falls_back_to_the_default_for_a_language_with_nothing_of_its_own()
        => Assert.Equal("Open Zorbic.", Brand.Expand("Open [[app]].", Language.Parse("en")));

    /// <summary>
    /// The token stands for the stem, so an inflection is written after it and one value covers
    /// every case. This is the whole reason it is not simply a per-language string table.
    /// </summary>
    [Fact]
    public void Leaves_inflection_outside_the_brackets()
        => Assert.Equal("Zaloguj się do Zorbika.", Brand.Expand("Zaloguj się do [[app]]a.", Language.Parse("pl")));

    [Fact]
    public void Leaves_a_text_without_tokens_exactly_as_it_was()
        => Assert.Equal("Nothing to expand.", Brand.Expand("Nothing to expand.", Language.Parse("pl")));

    /// <summary>
    /// The alternative is a narrator reading the brackets out loud, which is only ever discovered
    /// by listening to a finished film.
    /// </summary>
    [Fact]
    public void Refuses_a_token_nobody_declared()
    {
        var error = Assert.Throws<RenderException>(() => Brand.Expand("Open [[unknown]].", Language.Parse("en")));

        Assert.Contains("[[unknown]]", error.Message);
    }

    [Fact]
    public void Expands_every_token_in_one_text()
        => Assert.Equal("Zorbik i Zorbika", Brand.Expand("[[app]] i [[app]]a", Language.Parse("pl")));

    [Fact]
    public void Leaves_everything_alone_when_nothing_is_declared()
        => Assert.Equal("Plain text.", Pronunciation.None.Expand("Plain text.", Language.Parse("en")));

    [Fact]
    public void Writes_the_default_on_screen_whatever_the_narrator_says()
        => Assert.Equal("Zaloguj się do Zorbica.", Brand.Write("Zaloguj się do [[app]]a."));

    /// <summary>
    /// A brand declared only for the languages that mispronounce it is still spelled the way it
    /// is written, and the token's own name is that spelling.
    /// </summary>
    [Fact]
    public void Writes_the_bare_name_when_nothing_says_how_it_is_spelled()
    {
        var spokenOnly = new Pronunciation(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["Zorbic"] = new Dictionary<string, string> { ["pl"] = "Zorbik" },
        });

        Assert.Equal("Otwórz Zorbic.", spokenOnly.Write("Otwórz [[Zorbic]]."));
    }
}

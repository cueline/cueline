namespace Cueline.Tests;

/// <summary>A language checked once and carried as a value: canonical, comparable, and a string again where it leaves.</summary>
public sealed class LanguageTests
{
    /// <summary>
    /// Why: two spellings of one language must be one value, or a dictionary keyed by language holds
    /// the same voice twice and a folder is made for each spelling.
    /// </summary>
    [Theory]
    [InlineData("en", "en")]
    [InlineData("EN", "en")]
    [InlineData("pt_br", "pt-BR")]
    [InlineData("PT-br", "pt-BR")]
    [InlineData("zh-hant-tw", "zh-Hant-TW")]
    [InlineData("es-419", "es-419")]
    public void Holds_the_canonical_spelling(string written, string canonical)
    {
        var language = Language.Parse(written);

        Assert.Equal(canonical, language.Value);
        Assert.Equal(canonical, language.ToString());
        Assert.Equal(Language.Parse(canonical), language);
        Assert.Equal(Language.Parse(canonical).GetHashCode(), language.GetHashCode());
    }

    /// <summary>Why: what is not a language code is refused where it enters, with the code in the message.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("e")]
    [InlineData("english")]
    [InlineData("en--US")]
    [InlineData("en US")]
    [InlineData(" en")]
    public void Refuses_what_is_not_a_language_code(string written)
    {
        Assert.False(Language.TryParse(written, out var language));
        Assert.Equal(default, language);

        var thrown = Assert.Throws<ArgumentException>(() => Language.Parse(written));

        Assert.Contains($"'{written}'", thrown.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => (Language)written);
    }

    /// <summary>Why: a null is no language either, and TryParse says so instead of throwing.</summary>
    [Fact]
    public void Takes_null_as_no_language()
        => Assert.False(Language.TryParse(null, out _));

    /// <summary>
    /// Why: voice lists, story templates and services that know no regions ask for the primary
    /// subtag; it was worked out by hand in five places before.
    /// </summary>
    [Theory]
    [InlineData("pl", "pl")]
    [InlineData("pt-BR", "pt")]
    [InlineData("PT_br", "pt")]
    [InlineData("zh-Hant-TW", "zh")]
    [InlineData("fil", "fil")]
    public void Gives_its_primary_subtag_in_lower_case(string written, string primary)
        => Assert.Equal(primary, Language.Parse(written).Primary);

    /// <summary>Why: the explicit conversion checks like Parse, and the implicit one back gives the canonical string.</summary>
    [Fact]
    public void Converts_both_ways()
    {
        var language = (Language)"en_gb";
        string written = language;

        Assert.Equal("en-GB", written);
        Assert.Equal("en", Language.English.Value);
    }

    /// <summary>
    /// Why: a language never set must not slip into a speech-cache key or a folder name as an empty
    /// string; its value throws, while ToString stays safe for messages and the debugger.
    /// </summary>
    [Fact]
    public void A_default_language_has_no_value()
    {
        var unset = default(Language);

        Assert.Throws<InvalidOperationException>(() => unset.Value);
        Assert.Throws<InvalidOperationException>(() => (string)unset);
        Assert.Equal(string.Empty, unset.ToString());
    }
}

using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>The one rule for a language code in Cueline: BCP 47 in any spelling, kept in its canonical form.</summary>
public sealed class LanguageCodeTests
{
    /// <summary>
    /// Why: a person types <c>pt_br</c> or <c>EN</c>, an agent <c>pt-br</c>; all of them mean one language,
    /// so each spelling becomes the one BCP 47 writes, and a code already written that way stays as it is.
    /// </summary>
    [Theory]
    [InlineData("en", "en")]
    [InlineData("EN", "en")]
    [InlineData("pl", "pl")]
    [InlineData("fil", "fil")]
    [InlineData("en-GB", "en-GB")]
    [InlineData("en-gb", "en-GB")]
    [InlineData("pt_br", "pt-BR")]
    [InlineData("PT-BR", "pt-BR")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-br", "pt-BR")]
    [InlineData("zh-hant-tw", "zh-Hant-TW")]
    [InlineData("ZH_HANT_TW", "zh-Hant-TW")]
    [InlineData("sr-Latn-RS", "sr-Latn-RS")]
    [InlineData("es-419", "es-419")]
    [InlineData("de-DE-1996", "de-DE-1996")]
    [InlineData("sl-ROZAJ", "sl-rozaj")]
    [InlineData("en-x", "en-x")]
    [InlineData("en-US-x-TWAIN", "en-US-x-twain")]
    [InlineData("de-u-co-PHONEBK", "de-u-co-phonebk")]
    public void Takes_any_spelling_and_gives_the_canonical_one(string code, string canonical)
    {
        Assert.True(LanguageCode.TryNormalize(code, out var normalized));
        Assert.Equal(canonical, normalized);
        Assert.Equal(canonical, LanguageCode.Normalize(code));
        Assert.True(LanguageCode.IsValid(code));
    }

    /// <summary>
    /// Why: a language is two or three letters, then subtags of one to eight letters or digits; anything
    /// else is a typo the run should stop on rather than a film in a language nobody asked for.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("e")]
    [InlineData("engl")]
    [InlineData("english")]
    [InlineData("e1")]
    [InlineData("en-")]
    [InlineData("-en")]
    [InlineData("en--GB")]
    [InlineData("en_-GB")]
    [InlineData("en GB")]
    [InlineData(" en")]
    [InlineData("en ")]
    [InlineData("en-GB.")]
    [InlineData("../../etc")]
    [InlineData("en-abcdefghi")]
    [InlineData("pl-ł")]
    public void Refuses_what_is_not_a_language(string? code)
    {
        Assert.False(LanguageCode.TryNormalize(code, out var normalized));
        Assert.Null(normalized);
        Assert.False(LanguageCode.IsValid(code));
    }

    /// <summary>Why: a caller that has already checked the code may ask for the canonical form directly; a bad one is a bug there.</summary>
    [Fact]
    public void Normalize_throws_on_what_is_not_a_language()
        => Assert.Throws<ArgumentException>(() => LanguageCode.Normalize("en GB"));
}

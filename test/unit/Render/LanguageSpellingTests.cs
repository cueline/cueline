using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>A language named inside a story or in the lexicon: any spelling of a BCP 47 code, used in its canonical form.</summary>
public sealed class LanguageSpellingTests
{
    /// <summary>
    /// Why: <c>[[lang:en_us|...]]</c> and <c>[[lang:en-US|...]]</c> mean one language; the engine is sent the
    /// one form, and a code already written that way reaches it unchanged.
    /// </summary>
    [Theory]
    [InlineData("en-US", "en-US")]
    [InlineData("en-us", "en-US")]
    [InlineData("EN_US", "en-US")]
    [InlineData("en", "en")]
    [InlineData("sr-latn-rs", "sr-Latn-RS")]
    public void A_story_names_a_language_in_any_spelling(string written, string canonical)
    {
        var utterance = Directives.Read($"Użyj [[lang:{written}|Page Object]].", Language.Parse("pl"), Lexicon.Empty);

        Assert.Equal(canonical, Assert.Single(utterance.Parts.OfType<LanguagePart>()).Language);
    }

    /// <summary>Why: a language that is not a BCP 47 code still stops the run, as it always has.</summary>
    [Theory]
    [InlineData("en US")]
    [InlineData("en-")]
    [InlineData("e")]
    public void A_story_still_cannot_name_what_is_not_a_language(string written)
    {
        var error = Assert.Throws<RenderException>(() => Directives.Read($"Użyj [[lang:{written}|Page Object]].", Language.Parse("pl"), Lexicon.Empty));

        Assert.Contains("not a language code", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the lexicon's "lang" is the same rule as a story's — any spelling is taken and the entry,
    /// its inflected forms included, carries the canonical one.
    /// </summary>
    [Theory]
    [InlineData("en-US", "en-US")]
    [InlineData("en_us", "en-US")]
    [InlineData("EN", "en")]
    public void The_lexicon_names_a_language_in_any_spelling(string written, string canonical)
    {
        var lexicon = Words(new LexiconEntry { Lang = written, Forms = new Dictionary<string, LexiconForm> { ["Page Objectu"] = "Page Objectu" } });

        Assert.Equal(canonical, Assert.Single(lexicon.Entries(Language.Parse("pl"))).Value.Lang);
        Assert.Equal(canonical, Assert.IsType<TermPart>(lexicon.Find("Page Objectu", Language.Parse("pl")).Single()).Entry.Lang);
    }

    /// <summary>Why: a lexicon "lang" that is not a language is a mistake in cueline.json, reported where it is.</summary>
    [Theory]
    [InlineData("english")]
    [InlineData("en US")]
    [InlineData("en--US")]
    public void The_lexicon_still_refuses_what_is_not_a_language(string written)
    {
        var error = Assert.Throws<ProjectConfigException>(() => Words(new LexiconEntry { Lang = written }));

        Assert.Contains("is not a language code", error.Message, StringComparison.Ordinal);
    }

    private static Lexicon Words(LexiconEntry entry)
        => new(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry> { ["Page Object"] = entry },
        });
}

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// A steps.json left by a run before languages were canonical is read with every language in canonical
/// form, its descriptions as much as its titles, so nothing it says is lost on the way to the film.
/// </summary>
public sealed class DocumentLanguagesTests
{
    /// <summary>
    /// Why: the film looks its description up by the canonical language; a description written under
    /// "en-gb" was read under that key and the film's own "en-GB" never found it, so the film was
    /// described by its first narration instead, without a word.
    /// </summary>
    [Fact]
    public void A_description_under_an_older_spelling_is_read_under_the_canonical_language()
    {
        var read = DocumentLanguages.Of(Steps(new Dictionary<string, string> { ["en-gb"] = "How to add a customer." }));

        Assert.Equal(["en-GB"], read.Descriptions!.Keys);
        Assert.Equal("How to add a customer.", FilmDescription.Text(read, "en-GB"));
    }

    /// <summary>
    /// Why: two spellings of one language are one language; the description written first is kept, as
    /// the title written first is.
    /// </summary>
    [Fact]
    public void Two_spellings_of_one_language_keep_the_description_written_first()
    {
        var read = DocumentLanguages.Of(Steps(new Dictionary<string, string> { ["en-gb"] = "First.", ["en-GB"] = "Second." }));

        Assert.Equal("First.", Assert.Single(read.Descriptions!).Value);
    }

    /// <summary>Why: a story that declares no description reads with none, not with an empty map.</summary>
    [Fact]
    public void No_descriptions_stay_none()
        => Assert.Null(DocumentLanguages.Of(Steps(null)).Descriptions);

    private static StepsDocument Steps(IReadOnlyDictionary<string, string>? descriptions) => new(
        Json.FormatVersion,
        "customers",
        0,
        0,
        false,
        ["en-gb"],
        new Dictionary<string, string> { ["en-gb"] = "Customers" },
        [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en-gb"] = new(null, ["Open the customer list."]) })],
        Descriptions: descriptions);
}

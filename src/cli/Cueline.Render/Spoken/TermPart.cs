using Cueline.Artifacts;

namespace Cueline.Render.Spoken;

/// <summary>
/// A word the lexicon knows, as written in the story.
/// </summary>
/// <param name="Written">The text as the story has it, ending included: <c>Zorbicu</c>.</param>
/// <param name="Key">The lexicon's headword it was found by: <c>Zorbic</c>.</param>
/// <param name="Entry">What the lexicon says about it.</param>
/// <param name="Suffix">The inflected ending that follows the headword, hyphen dropped, in small letters: <c>u</c>; empty for the word itself.</param>
internal sealed record TermPart(string Written, string Key, LexiconEntry Entry, string Suffix) : UtterancePart
{
    /// <summary>
    /// The headword as the story writes it, without the ending and its hyphen: <c>Trefony</c> for the
    /// headword <c>trefony</c> at the start of a sentence, <c>MEPS</c> in <c>MEPS-ie</c>.
    /// </summary>
    public string Word
    {
        get
        {
            var word = Written[..^Suffix.Length];

            return Suffix.Length > 0 && word.EndsWith('-') ? word[..^1] : word;
        }
    }

    /// <summary>
    /// What to say when the engine can do nothing better than read text: the entry's <c>say</c> (or the
    /// word as written), the ending after it, and a spelled word as its letters.
    /// </summary>
    public string Substitute
        => Entry.Spell
            ? Spelled(Key) + (Suffix.Length > 0 ? "-" + Suffix : string.Empty)
            : (Entry.Say ?? Word) + Suffix;

    /// <summary>Letters, one by one: <c>NIP</c> becomes <c>N-I-P</c>.</summary>
    internal static string Spelled(string word) => string.Join("-", Letters(word));

    /// <summary>The letters a spelled word is said as: <c>N</c>, <c>I</c>, <c>P</c> — spaces and hyphens left out.</summary>
    internal static IEnumerable<string> Letters(string word)
    {
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(word);

        // By text element, not by char: a letter outside the basic plane is two chars, and split
        // apart it is two halves no engine can read.
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();

            if (!string.IsNullOrWhiteSpace(element) && element != "-")
                yield return element;
        }
    }
}

namespace Cueline.Artifacts;

/// <summary>
/// One inflected form in a lexicon entry's <c>forms</c>: what to say and, when a respelling is not
/// enough, its phonemes. Written as a plain string it is <see cref="Say"/> alone — <c>"Zorbicu": "Zorpiku"</c>.
/// A form is a headword of its own, so it is said the way an entry with the same two fields is.
/// </summary>
internal sealed record LexiconForm
{
    /// <summary>What to say instead, as ordinary text.</summary>
    public string? Say { get; init; }

    /// <summary>How it sounds in the International Phonetic Alphabet, for the engines that take phonemes.</summary>
    public string? Ipa { get; init; }

    /// <summary>A form written as a string: what to say, nothing else.</summary>
    public static LexiconForm FromSay(string say) => new() { Say = say };

    /// <summary>A form written as a string: what to say, nothing else.</summary>
    public static implicit operator LexiconForm(string say) => FromSay(say);

    /// <summary>The form as an entry of its own, in the language of the entry it belongs to.</summary>
    /// <param name="parent">The entry that lists the form.</param>
    public LexiconEntry ToEntry(LexiconEntry parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        return new LexiconEntry { Say = Say, Ipa = Ipa, Lang = parent.Lang };
    }
}

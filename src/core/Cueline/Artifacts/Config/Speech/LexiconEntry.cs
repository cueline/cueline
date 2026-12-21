namespace Cueline.Artifacts;

/// <summary>
/// One word in <c>"lexicon"</c>: how the narrator says it. Written as a plain string it is
/// <see cref="Say"/> alone — <c>"Zorbic": "Zorbik"</c>.
/// </summary>
internal sealed record LexiconEntry
{
    /// <summary>What to say instead, as ordinary text. The one thing every engine understands.</summary>
    public string? Say { get; init; }

    /// <summary>How it sounds in the International Phonetic Alphabet, for the engines that take phonemes.</summary>
    public string? Ipa { get; init; }

    /// <summary>Whether it is read letter by letter: <c>NIP</c> as N-I-P.</summary>
    public bool Spell { get; init; }

    /// <summary>The language it is read in when that is not the sentence's — <c>"en-US"</c> for "Page Object" in Polish.</summary>
    public string? Lang { get; init; }

    /// <summary>Inflected forms the rule does not cover: the written form, then what to say and, when the sound needs it, its phonemes.</summary>
    public Dictionary<string, LexiconForm>? Forms { get; init; }

    /// <summary>
    /// Whether the word is found only in the case it is written in. Off, <c>MEPS</c> is also found as
    /// <c>meps</c> or <c>Meps</c>; a spelled word always matches its case, so <c>NIP</c> never spells "nip".
    /// </summary>
    public bool MatchCase { get; init; }

    /// <summary>Whether the word is found only as written, letter case included: <see cref="MatchCase"/> or <see cref="Spell"/>.</summary>
    public bool MatchesCase => MatchCase || Spell;
}

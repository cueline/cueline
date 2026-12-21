using Cueline.Artifacts;

namespace Cueline.Render.Spoken;

/// <summary>
/// The project's <c>"lexicon"</c>: words written one way and said another, found in every cue without
/// the story marking them.
/// <para>
/// <b>How a word is found</b>, in this order:
/// </para>
/// <list type="number">
/// <item>The longest headword wins: <c>MEPS-A</c> before <c>MEPS</c>, <c>Page Object</c> before <c>Page</c>.</item>
/// <item>Case does not matter: <c>MEPS</c> is found as <c>meps</c> and <c>Meps</c> too, the same in every culture.
/// Where two headwords differ only in case, the one written exactly as the text wins. A spelled word, and an
/// entry with <c>matchCase</c>, is found only as written: <c>NIP</c> never spells "nip".</item>
/// <item>A headword has to start a word: <c>MEPS</c> inside <c>XMEPS</c> is not touched.</item>
/// <item>A headword followed by an ending in <b>small</b> letters, with a hyphen or without, is that word
/// inflected: <c>Zorbicu</c>, <c>MEPS-ie</c>. The headword is replaced, the ending kept, the hyphen dropped.
/// The ending follows the case the word is written in, so a word written in capitals takes an ending in
/// capitals too: <c>MEPSY</c> is <c>MEPS</c> with <c>y</c>. Not for a spelled word or an entry with
/// <c>matchCase</c>: an acronym runs into longer ones, so a capital after it is another word — <c>JS</c>
/// leaves <c>JSON</c> alone, <c>SQL</c> leaves <c>SQLITE</c>.</item>
/// <item>A <b>capital</b> letter or a digit after a hyphen is never an ending: <c>MEPS-B</c> is another name.
/// Without an entry of its own it is left as written, and the render says so.</item>
/// <item><c>forms</c> lists endings the rule gets wrong, each with a <c>say</c> and, where a respelling is not
/// enough, its own <c>ipa</c>; a form is a headword of its own, so it wins by length.</item>
/// </list>
/// <para>
/// The screen never sees any of this: subtitles, the guide and the titles keep what the story wrote.
/// </para>
/// </summary>
internal sealed class Lexicon
{
    private readonly Dictionary<Language, List<Headword>> _byLanguage = [];

    /// <summary>A lexicon with no words in it.</summary>
    public static Lexicon Empty { get; } = new(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>());

    /// <inheritdoc cref="Lexicon"/>
    /// <param name="entries">Per language, the headword and its entry, as <c>cueline.json</c> has them.</param>
    public Lexicon(IReadOnlyDictionary<string, IReadOnlyDictionary<string, LexiconEntry>> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        foreach (var (key, words) in entries)
        {
            // The keys were made canonical as cueline.json and the lexicon files were read.
            var language = Language.Parse(key);
            var list = new List<Headword>();

            foreach (var (written, given) in words)
            {
                Check(language, written, given);

                var entry = given.Lang is null ? given : given with { Lang = LanguageCode.Normalize(given.Lang) };

                Add(list, language, new Headword(written, written, entry, entry.MatchesCase));

                foreach (var (form, said) in entry.Forms ?? [])
                {
                    CheckForm(language, written, form, said);

                    Add(list, language, new Headword(form, written, said.ToEntry(entry), entry.MatchesCase));
                }
            }

            // Longest first, so MEPS-A is tried before MEPS; ties in ordinal order, so the result
            // never depends on the order the file happened to list them in.
            list.Sort((a, b) => b.Text.Length != a.Text.Length
                ? b.Text.Length.CompareTo(a.Text.Length)
                : string.CompareOrdinal(a.Text, b.Text));

            _byLanguage[language] = list;
        }
    }

    /// <summary>The languages this lexicon has words for.</summary>
    public IEnumerable<Language> Languages => _byLanguage.Keys;

    /// <summary>Whether this lexicon has no words in any language.</summary>
    public bool IsEmpty => _byLanguage.Values.All(l => l.Count == 0);

    /// <summary>The headwords of one language and their entries, forms left out.</summary>
    public IReadOnlyList<KeyValuePair<string, LexiconEntry>> Entries(Language language)
        => Words(language) is { } words
            ? [.. words.Where(w => w.Text == w.Key).Select(w => KeyValuePair.Create(w.Key, w.Entry)).OrderBy(p => p.Key, StringComparer.Ordinal)]
            : [];

    /// <summary>
    /// The spellings a dictionary that matches in one case (PLS) needs to find <paramref name="written"/>
    /// as this lexicon does: the word as written and, unless <paramref name="entry"/> matches case, in
    /// small letters, with a capital first and in capitals — culture-invariant, each spelling once.
    /// </summary>
    public static IReadOnlyList<string> Spellings(string written, LexiconEntry entry)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(entry);

        if (entry.MatchesCase || written.Length == 0)
            return [written];

        var lower = written.ToLowerInvariant();

        return [.. new[] { written, lower, char.ToUpperInvariant(lower[0]) + lower[1..], written.ToUpperInvariant() }.Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Takes a piece of prose apart into what is said as written and what the lexicon recognised.
    /// Plain text comes back as one <see cref="PlainPart"/> holding exactly the same characters.
    /// </summary>
    /// <param name="text">The prose.</param>
    /// <param name="language">The language it is said in.</param>
    /// <param name="warnings">Where to say which words were seen and deliberately left alone.</param>
    public IReadOnlyList<UtterancePart> Find(string text, Language language, ICollection<string>? warnings = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (Words(language) is not { Count: > 0 } words)
            return text.Length == 0 ? [] : [new PlainPart(text)];

        var parts = new List<UtterancePart>();
        var plain = 0;
        var i = 0;

        while (i < text.Length)
        {
            if (!StartsWord(text, i) || Match(text, i, words, warnings) is not { } found)
            {
                i++;
                continue;
            }

            if (i > plain)
                parts.Add(new PlainPart(text[plain..i]));

            parts.Add(found.Part);
            i += found.Length;
            plain = i;
        }

        if (plain < text.Length)
            parts.Add(new PlainPart(text[plain..]));

        return parts;
    }

    /// <summary>A headword or form written twice would make the file's order decide which wins; it is refused.</summary>
    private static void Add(List<Headword> list, Language language, Headword word)
    {
        if (list.FirstOrDefault(w => w.Text == word.Text) is { } known)
            throw new ProjectConfigException(
                $"\"lexicon.{language}\" in cueline.json says how to say '{word.Text}' twice — " +
                $"{(known.Key == known.Text ? "as a word" : $"as a form of '{known.Key}'")} and " +
                $"{(word.Key == word.Text ? "as a word" : $"as a form of '{word.Key}'")}. Keep one.");

        list.Add(word);
    }

    /// <summary>
    /// The language whose words a text in <paramref name="language"/> is searched for: its own, or —
    /// when it has none of its own — its primary language, so "pl-PL" reads the "pl" words.
    /// </summary>
    public Language WordsOf(Language language)
        => _byLanguage.ContainsKey(language) ? language : Language.Parse(language.Primary);

    private List<Headword>? Words(Language language) => _byLanguage.GetValueOrDefault(WordsOf(language));

    /// <summary>
    /// The headwords found at <paramref name="at"/>, in the order they are tried: longest first, then the one
    /// written exactly as the text before one that differs only in case, then in ordinal order.
    /// </summary>
    private static IEnumerable<Headword> Candidates(string text, int at, List<Headword> words)
        => words
            .Where(w => at + w.Text.Length <= text.Length
                && string.Compare(text, at, w.Text, 0, w.Text.Length, w.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase) == 0)
            .OrderByDescending(w => w.Text.Length)
            .ThenBy(w => string.CompareOrdinal(text, at, w.Text, 0, w.Text.Length) == 0 ? 0 : 1);

    private static (UtterancePart Part, int Length)? Match(string text, int at, List<Headword> words, ICollection<string>? warnings)
    {
        foreach (var word in Candidates(text, at, words))
        {
            var end = at + word.Text.Length;

            switch (Follows(text, at, end, word))
            {
                case Next.Boundary:
                    return (new TermPart(text[at..end], word.Key, word.Entry, string.Empty), word.Text.Length);

                case Next.Ending:
                    if (WithEnding(text, at, end, word) is { } inflected)
                        return (inflected, inflected.Written.Length);

                    continue;

                case Next.Capital:
                    if (warnings is not null)
                        warnings.Add(
                            $"'{text[at..WordEnd(text, end + 1)]}' starts like '{word.Text}' from the lexicon, but a capital or a digit after a hyphen " +
                            $"is another name, not an ending. It is read as written; give it an entry of its own to say it differently.");

                    // A shorter headword cannot do better: it would be followed by the same word.
                    return null;

                default:
                    continue;
            }
        }

        return null;
    }

    /// <summary>
    /// The headword with the ending after it, to the end of the word; <c>null</c> when the ending is
    /// followed by another letter or a digit — part of some other word that happens to start the same way.
    /// The ending is in one case: small letters, or capitals after a word written in capitals
    /// (<c>MEPSY</c>) when the headword is found in any case; it is said in small letters.
    /// </summary>
    private static TermPart? WithEnding(string text, int at, int end, Headword word)
    {
        var hyphen = text[end] == '-' ? 1 : 0;
        var stop = end + hyphen;
        Func<char, bool> sameCase = char.IsUpper(text[stop]) ? char.IsUpper : char.IsLower;

        while (stop < text.Length && sameCase(text[stop]))
            stop++;

        if (stop < text.Length && char.IsLetterOrDigit(text[stop]))
            return null;

        return new TermPart(text[at..stop], word.Key, word.Entry, text[(end + hyphen)..stop].ToLowerInvariant());
    }

    /// <summary>Where a word with hyphens in it, from <paramref name="from"/>, ends.</summary>
    private static int WordEnd(string text, int from)
    {
        var stop = from;

        while (stop < text.Length && (char.IsLetterOrDigit(text[stop]) || text[stop] == '-'))
            stop++;

        return stop;
    }

    /// <summary>
    /// What follows a headword decides whether it is the word, an inflection of it, or part of another word.
    /// Capitals straight after a word written in capitals are its ending (<c>MEPSY</c>), unless the headword
    /// keeps its written case — a spelled word or one with <c>matchCase</c> is an acronym, and capitals after
    /// it make a longer one (<c>JSON</c> after <c>JS</c>). After a hyphen they are always another name (<c>MEPS-B</c>).
    /// </summary>
    private static Next Follows(string text, int at, int end, Headword word)
    {
        if (end >= text.Length)
            return Next.Boundary;

        var c = text[end];

        if (c == '-')
        {
            if (end + 1 >= text.Length)
                return Next.Boundary;

            var after = text[end + 1];

            return char.IsLower(after) ? Next.Ending
                : char.IsUpper(after) || char.IsDigit(after) ? Next.Capital
                : char.IsLetter(after) ? Next.Other
                : Next.Boundary;
        }

        return char.IsLower(c) || char.IsUpper(c) && !word.MatchCase && InCapitals(text, at, end) ? Next.Ending
            : char.IsLetterOrDigit(c) ? Next.Other
            : Next.Boundary;
    }

    /// <summary>Whether the text from <paramref name="at"/> to <paramref name="end"/> has letters, none of them small.</summary>
    private static bool InCapitals(string text, int at, int end)
    {
        var letters = false;

        for (var i = at; i < end; i++)
        {
            if (char.IsLower(text[i]))
                return false;

            letters |= char.IsLetter(text[i]);
        }

        return letters;
    }

    private static bool StartsWord(string text, int at) => at == 0 || !char.IsLetterOrDigit(text[at - 1]);

    private static void Check(Language language, string written, LexiconEntry entry)
    {
        var at = $"\"lexicon.{language}.{written}\" in cueline.json";

        if (string.IsNullOrWhiteSpace(written) || written != written.Trim())
            throw new ProjectConfigException(
                $"\"lexicon.{language}\" in cueline.json has a headword that is empty or starts or ends with a space.");

        if (entry is null)
            throw new ProjectConfigException($"{at} is empty. Write what to say, or an entry with \"say\", \"ipa\", \"spell\" or \"lang\".");

        if (entry.Say is null && entry.Ipa is null && !entry.Spell && entry.Lang is null && entry.Forms is null)
            throw new ProjectConfigException(
                $"{at} says nothing about how to say it. Write what to say — \"{written}\": \"...\" — or an entry with " +
                "\"say\", \"ipa\", \"spell\", \"lang\" or \"forms\".");

        CheckFields(at, entry);
    }

    /// <summary>A form needs the written form and something to say: its <c>say</c>, its <c>ipa</c>, or both.</summary>
    private static void CheckForm(Language language, string written, string form, LexiconForm said)
    {
        var at = $"\"lexicon.{language}.{written}.forms\" in cueline.json";

        if (string.IsNullOrWhiteSpace(form) || said is null || (said.Say is null && said.Ipa is null))
            throw new ProjectConfigException(
                $"{at} has an empty form or an empty value. " +
                "Write the inflected form as it appears in the story, then what to say: { \"MEPS-ie\": \"Mepsie\" }, " +
                "or its phonemes too: { \"MEPS-ie\": { \"say\": \"Mepsie\", \"ipa\": \"ˈmɛpsjɛ\" } }.");

        if (said.Say is not null && string.IsNullOrWhiteSpace(said.Say))
            throw new ProjectConfigException($"{at} has an empty \"say\" for '{form}', which would make the narrator skip the word.");

        if (said.Ipa is not null && string.IsNullOrWhiteSpace(said.Ipa))
            throw new ProjectConfigException($"{at} has an empty \"ipa\" for '{form}'. Leave it out, or write the phonemes.");
    }

    /// <summary>Checks each field an entry writes on its own, and the two that cannot go together.</summary>
    private static void CheckFields(string at, LexiconEntry entry)
    {
        if (entry.Say is not null && string.IsNullOrWhiteSpace(entry.Say))
            throw new ProjectConfigException($"{at}.say is empty, which would make the narrator skip the word.");

        if (entry.Ipa is not null && string.IsNullOrWhiteSpace(entry.Ipa))
            throw new ProjectConfigException($"{at}.ipa is empty. Leave it out, or write the phonemes.");

        if (entry.Spell && entry.Say is not null)
            throw new ProjectConfigException(
                $"{at} has both \"spell\" and \"say\". \"spell\" reads the written letters one by one; \"say\" says something " +
                "else instead. Keep the one you mean.");

        if (entry.Lang is not null && !LanguageCode.IsValid(entry.Lang))
            throw new ProjectConfigException(
                $"{at}.lang is '{entry.Lang}', which is not a language code. Write it as \"en-US\", \"de-DE\" or \"en\".");
    }

    private enum Next
    {
        Boundary,
        Ending,
        Capital,
        Other,
    }

    /// <summary>Something the text is searched for: a headword, or one of its forms, and whether only its written case counts.</summary>
    private sealed record Headword(string Text, string Key, LexiconEntry Entry, bool MatchCase);
}

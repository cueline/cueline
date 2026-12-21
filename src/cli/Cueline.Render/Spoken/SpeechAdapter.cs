namespace Cueline.Render.Spoken;

/// <summary>
/// Turns a paragraph into what one engine can say, word by word, in this order:
/// <list type="number">
/// <item>the engine's own way, when it has one and the lexicon entry describes it — phonemes,
/// spelling, another language;</item>
/// <item>otherwise the text replaced: the entry's <c>say</c>, the ending kept;</item>
/// <item>and when even that would lose something — a foreign word with nothing to say instead,
/// a pause the engine cannot make — the word as written, and a warning in the render's report.</item>
/// </list>
/// </summary>
internal static class SpeechAdapter
{
    /// <summary>Makes a paragraph ready for an engine that can do <paramref name="can"/>.</summary>
    /// <param name="utterance">The paragraph.</param>
    /// <param name="can">What the engine can do, for the voice that will say it.</param>
    /// <param name="language">The language the paragraph is said in.</param>
    /// <param name="who">The engine and voice, as the warnings name them.</param>
    /// <param name="warnings">Where to say what had to be given up.</param>
    public static SpokenLine Adapt(
        Utterance utterance, SpeechCapabilities can, Language language, string who, ICollection<string>? warnings = null)
    {
        ArgumentNullException.ThrowIfNull(utterance);
        ArgumentNullException.ThrowIfNull(can);

        var nodes = new List<SpokenNode>();

        foreach (var part in utterance.Parts)
            nodes.AddRange(Adapt(part, can, language, who, warnings));

        return new SpokenLine(Merge(nodes));
    }

    private static IEnumerable<SpokenNode> Adapt(
        UtterancePart part, SpeechCapabilities can, Language language, string who, ICollection<string>? warnings)
    {
        switch (part)
        {
            case PlainPart plain:
                return [new WordsNode(plain.Text)];

            case TermPart term:
                return Term(term, can, who, warnings);

            case PausePart pause:
                return Pause(pause, can, who, warnings);

            case EmphasisPart emphasis:
                return Emphasis(emphasis, can, language, who, warnings);

            case LanguagePart foreign when can.Language:
                return [new LanguageNode(foreign.Language, [new WordsNode(foreign.Text)])];

            case LanguagePart foreign:
                warnings?.Add($"{who} cannot switch language inside a sentence; '{foreign.Text}' is read in the sentence's language.");
                return [new WordsNode(foreign.Text)];

            case SayAsPart sayAs:
                return SayAs(sayAs, can, language, who, warnings);

            default:
                throw new InvalidOperationException($"Unknown part of a paragraph: {part.GetType().Name}.");
        }
    }

    private static List<SpokenNode> Pause(PausePart pause, SpeechCapabilities can, string who, ICollection<string>? warnings)
    {
        if (!can.Pause)
        {
            warnings?.Add($"{who} cannot pause inside a paragraph; [[pause:{pause.Ms}]] is left out. Split the paragraph to get a breath.");
            return [];
        }

        if (can.MaxPauseMs is { } most && pause.Ms > most)
        {
            warnings?.Add($"{who} pauses at most {most} ms inside a paragraph; [[pause:{pause.Ms}]] is {most} ms.");
            return [new PauseNode(most)];
        }

        return [new PauseNode(pause.Ms)];
    }

    private static List<SpokenNode> Emphasis(
        EmphasisPart emphasis, SpeechCapabilities can, Language language, string who, ICollection<string>? warnings)
    {
        var inner = emphasis.Inner.SelectMany(p => Adapt(p, can, language, who, warnings)).ToList();

        if (can.Emphasis)
            return [new EmphasisNode(Merge(inner))];

        warnings?.Add($"{who} cannot stress a word; '{emphasis.Written}' is said without stress.");
        return inner;
    }

    private static List<SpokenNode> Term(TermPart term, SpeechCapabilities can, string who, ICollection<string>? warnings)
    {
        var entry = term.Entry;
        var inner = TermWords(term, can, who, warnings);

        if (entry.Lang is null)
            return inner;

        if (can.Language)
            // The lexicon made the entry's language canonical when it was read.
            return [new LanguageNode(Language.Parse(entry.Lang), inner)];

        // Phonemes keep the word's sound without the language; with neither, nothing the entry asks for is said.
        if (entry.Say is null && !entry.Spell && !UsesPhonemes(term, can))
            warnings?.Add(
                $"{who} cannot switch language inside a sentence; '{term.Written}' is read in the sentence's language. " +
                "Add \"say\" to the entry to say it some other way.");

        return inner;
    }

    /// <summary>What would be said for a term, before a language is wrapped round it.</summary>
    private static List<SpokenNode> TermWords(TermPart term, SpeechCapabilities can, string who, ICollection<string>? warnings)
    {
        var entry = term.Entry;
        var suffix = term.Suffix;

        if (UsesPhonemes(term, can))
            return [new PhonemeNode(term.Written, entry.Ipa!, entry.Say ?? term.Written)];

        if (entry.Spell && can.Spell)
            return suffix.Length == 0
                ? [new SayAsNode("characters", null, term.Key)]
                : [new SayAsNode("characters", null, term.Key), new WordsNode(suffix)];

        if (entry.Spell || entry.Say is not null)
            return can.Alias ? [new AliasNode(term.Written, term.Substitute)] : [new WordsNode(term.Substitute)];

        if (entry.Ipa is not null && entry.Lang is null)
        {
            warnings?.Add(
                $"{who} takes no phonemes{(suffix.Length > 0 ? " for an inflected form" : string.Empty)}, and '{term.Word}' has no \"say\" to fall back on; " +
                $"'{term.Written}' is read as written. Add \"say\" to it in the lexicon.");
            return [new WordsNode(term.Written)];
        }

        // Only a language, or forms alone: the word as written, with the hyphen of an ending dropped.
        return [new WordsNode(term.Word + suffix)];
    }

    /// <summary>Whether the engine says the term from its phonemes: an uninflected form, one word where it takes no more.</summary>
    private static bool UsesPhonemes(TermPart term, SpeechCapabilities can)
        => term.Entry.Ipa is not null && can.Phonemes && term.Suffix.Length == 0
            && !(can.PhonemesSingleWordOnly && term.Written.Any(char.IsWhiteSpace));

    private static IEnumerable<SpokenNode> SayAs(SayAsPart part, SpeechCapabilities can, Language language, string who, ICollection<string>? warnings)
    {
        if (part.Kind == "version")
            return [new WordsNode(Version(part.Text, language))];

        if (part.Kind == "spell")
        {
            if (can.Spell)
                return [new SayAsNode("characters", null, part.Text)];

            return [new WordsNode(TermPart.Spelled(part.Text))];
        }

        if (can.SayAs)
            return [new SayAsNode(InterpretAs(part.Kind), Format(part), part.Text)];

        warnings?.Add($"{who} does not know dates or numbers; '{part.Text}' is read as written.");

        return [new WordsNode(part.Text)];
    }

    private static string InterpretAs(string kind) => kind switch
    {
        "number" => "cardinal",
        // Azure also has "number_digit", Google's documentation does not list it; both read
        // "characters" one by one, digits included.
        "digits" => "characters",
        _ => kind,
    };

    private static string? Format(SayAsPart part)
        => part.Format ?? (part.Kind == "date" ? DateOrder(part.Text) : null);

    /// <summary>
    /// A date with no order given: year first when it starts with four digits (2026-11-12), and
    /// otherwise day, month, year — how most of the languages Cueline speaks write one.
    /// </summary>
    private static string DateOrder(string text)
    {
        var digits = text.TakeWhile(char.IsDigit).Count();

        return digits == 4 ? "ymd" : "dmy";
    }

    /// <summary>
    /// A version said as its numbers and the word for the dot between them: <c>v0.2.0</c> in Polish is
    /// "0 kropka 2 kropka 0". No engine has a reading for versions of its own, so this is the same for all.
    /// </summary>
    internal static string Version(string text, Language language)
    {
        var trimmed = text.Trim();

        if (trimmed.Length > 1 && (trimmed[0] is 'v' or 'V') && char.IsDigit(trimmed[1]))
            trimmed = trimmed[1..];

        var dot = Dots.GetValueOrDefault(language.Primary, "point");

        return string.Join($" {dot} ", trimmed.Split('.', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()));
    }

    /// <summary>The word for the dot between the numbers of a version, by the language's primary subtag; "point" for the rest.</summary>
    private static readonly Dictionary<string, string> Dots = new(StringComparer.Ordinal)
    {
        ["pl"] = "kropka",
        ["de"] = "Punkt",
        ["fr"] = "point",
        ["es"] = "punto",
        ["it"] = "punto",
        ["pt"] = "ponto",
        ["nl"] = "punt",
        ["cs"] = "tečka",
        ["uk"] = "крапка",
    };

    /// <summary>Neighbouring text joined, so a line with nothing special in it is one piece of text.</summary>
    private static List<SpokenNode> Merge(List<SpokenNode> nodes)
    {
        var merged = new List<SpokenNode>(nodes.Count);

        foreach (var node in nodes)
        {
            if (node is WordsNode { Text.Length: 0 })
                continue;

            if (node is WordsNode next && merged.Count > 0 && merged[^1] is WordsNode previous)
                merged[^1] = new WordsNode(previous.Text + next.Text);
            else
                merged.Add(node);
        }

        return merged;
    }
}

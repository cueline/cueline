using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Cueline.Artifacts;

namespace Cueline.Render.Spoken;

/// <summary>
/// What a story can ask of the narrator inside a cue, in the same double brackets as a pronunciation
/// token — with a colon, which a token never has:
/// <list type="table">
/// <item><term><c>[[pause:300]]</c></term><description>a pause of 300 ms (<c>300ms</c>, <c>1.5s</c> too)</description></item>
/// <item><term><c>[[em:zapisz]]</c></term><description>the word said with stress</description></item>
/// <item><term><c>[[spell:PDF]]</c></term><description>letter by letter</description></item>
/// <item><term><c>[[lang:en-US|Page Object]]</c></term><description>in another language</description></item>
/// <item><term><c>[[date:12.11.2026]]</c>, <c>[[date:mdy|11/12/2026]]</c></term><description>a date; day, month, year unless the order is given</description></item>
/// <item><term><c>[[time:14:30]]</c>, <c>[[number:1200]]</c>, <c>[[ordinal:3]]</c>, <c>[[digits:4711]]</c>, <c>[[telephone:+48 600 100 200]]</c></term><description>what the name says</description></item>
/// <item><term><c>[[version:0.2.0]]</c></term><description>a version number, its dots said</description></item>
/// <item><term><c>[[voice:client]]</c></term><description>the whole paragraph in a voice from <c>"cast"</c></description></item>
/// <item><term><c>[[style:cheerful]]</c></term><description>the whole paragraph in another speaking style (Azure)</description></item>
/// <item><term><c>[[at:save|Save]]</c>, <c>[[at:Save]]</c></term><description>a word the step does something on — its <c>.At("save", ...)</c> — when it is said; said and shown as the words</description></item>
/// </list>
/// <para>
/// On screen each one is what it wraps — <c>[[em:zapisz]]</c> reads "zapisz", <c>[[pause:300]]</c>
/// nothing at all — so subtitles and the guide never show a bracket.
/// </para>
/// </summary>
internal static partial class Directives
{
    /// <summary>Every kind of bracket the narrator understands.</summary>
    public static IReadOnlyList<string> Kinds { get; } =
        ["pause", "em", "spell", "lang", "date", "time", "number", "ordinal", "digits", "telephone", "version", "voice", "style", WordMarks.Kind];

    /// <summary>The kinds that say something about a meaning (a date, a number) rather than about a voice.</summary>
    internal static IReadOnlyList<string> SayAsKinds { get; } = ["spell", "date", "time", "number", "ordinal", "digits", "telephone", "version"];

    private static readonly string[] DateFormats = ["dmy", "mdy", "ymd", "ym", "my", "md", "dm", "d", "m", "y"];
    private static readonly string[] TimeFormats = ["hms12", "hms24"];

    /// <summary>The longest pause a bracket may ask for. Longer than this is a hold, which is the step's business.</summary>
    public const int MaxPauseMs = 10000;

    /// <summary>Whether a text has any bracket with a colon in it.</summary>
    public static bool Any(string text) => text.Contains("[[", StringComparison.Ordinal) && Directive().IsMatch(text);

    /// <summary>
    /// The text as the viewer reads it: each bracket replaced by what it wraps, and the ones that wrap
    /// nothing — a pause, a voice, a style — taken out together with one space beside them.
    /// </summary>
    public static string Write(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!Any(text))
            return text;

        var written = new StringBuilder(text.Length);
        var at = 0;

        foreach (Match match in Directive().Matches(text))
        {
            var kind = match.Groups[1].Value;
            var value = match.Groups[2].Value;
            var start = match.Index;
            var end = match.Index + match.Length;

            written.Append(text, at, start - at);

            if (kind is "pause" or "voice" or "style")
            {
                // One space goes with it, so "Kliknij [[pause:300]] zapisz" reads "Kliknij zapisz".
                // Only where that leaves the words apart: "a [[pause:300]] b" reads "a b", while
                // "a[[pause:300]] b" keeps its space.
                var spaceBefore = written.Length == 0 || written[^1] == ' ';
                var spaceAfter = end >= text.Length || text[end] == ' ';

                if (spaceBefore && spaceAfter)
                {
                    if (end < text.Length)
                        end++;
                    else if (written.Length > 0)
                        written.Length--;
                }
            }
            else
            {
                written.Append(Shown(kind, value));
            }

            at = end;
        }

        written.Append(text, at, text.Length - at);

        return written.ToString();
    }

    /// <summary>
    /// Where each word marked with <c>[[at:name|words]]</c> stands in the text as the viewer reads it
    /// (<see cref="Write"/>): its name, and the number of the first word it wraps, counting the words
    /// of the written text from zero. A mark written against the word before it
    /// (<c>do[[at:Save]]</c>) is in that word.
    /// </summary>
    /// <param name="text">The paragraph, its pronunciation tokens already written out.</param>
    public static IReadOnlyList<(string Name, int Word)> Anchors(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!WordMarks.Any(text))
            return [];

        // The words of each mark are flagged with a character no story writes, and the whole text is
        // written once: the word that carries a flag is the mark's, whatever the brackets around it
        // took away. Writing the text before a mark on its own would end at the mark and count a
        // pause right before it as the end of the text.
        var names = new List<string>();
        var flagged = Directive().Replace(text, match =>
        {
            if (match.Groups[1].Value != WordMarks.Kind)
                return match.Value;

            var (name, words) = WordMarks.Split(match.Groups[2].Value);

            names.Add(name);

            // On the first word itself, after any space the mark starts with.
            var trimmed = words.TrimStart();

            return $"[[{WordMarks.Kind}:{name}|{words[..(words.Length - trimmed.Length)]}{Flag}{trimmed}]]";
        });

        var anchors = new List<(string, int)>();
        var written = Write(flagged).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        for (var word = 0; word < written.Length && anchors.Count < names.Count; word++)
        {
            foreach (var _ in written[word].Where(c => c == Flag))
                anchors.Add((names[anchors.Count], word));
        }

        return anchors;
    }

    /// <summary>A character from Unicode's private use area, which marks a marked word while it is counted.</summary>
    private const char Flag = '';

    /// <summary>
    /// Reads a paragraph into an <see cref="Utterance"/>: the brackets taken apart, and every piece of
    /// prose between them searched for lexicon words. A paragraph with neither comes back as one
    /// <see cref="PlainPart"/> holding exactly the text it was given.
    /// </summary>
    /// <param name="text">The paragraph, its pronunciation tokens already expanded.</param>
    /// <param name="language">The language it is said in.</param>
    /// <param name="lexicon">The project's lexicon.</param>
    /// <param name="warnings">Where to say what was seen and left alone.</param>
    public static Utterance Read(string text, Language language, Lexicon lexicon, ICollection<string>? warnings = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(lexicon);

        if (!text.Contains("[[", StringComparison.Ordinal))
            return new Utterance(lexicon.Find(text, language, warnings));

        var parts = new List<UtterancePart>();
        string? role = null;
        string? style = null;
        var at = 0;

        foreach (Match match in Directive().Matches(text))
        {
            var kind = match.Groups[1].Value;
            var value = match.Groups[2].Value;
            var before = text[at..match.Index];
            var end = match.Index + match.Length;
            var paragraphWide = kind is "voice" or "style";

            if (paragraphWide)
            {
                (before, end) = TakenOut(text, match, before);

                if (kind == "voice")
                    role = Setting(kind, value, role);
                else
                    style = Setting(kind, value, style);
            }

            parts.AddRange(lexicon.Find(before, language, warnings));

            // A marked word is said as the words it wraps, and nothing else: the clip and its key are
            // what they would be without the mark, so marking a word never says a sentence again.
            if (kind == WordMarks.Kind)
                parts.AddRange(lexicon.Find(WordMarks.Split(value).Words, language, warnings));
            else if (!paragraphWide)
                parts.Add(Part(kind, value, language, lexicon, warnings, match.Value));

            at = end;
        }

        parts.AddRange(lexicon.Find(text[at..], language, warnings));

        Unknown(text);
        Leftover(parts);

        return new Utterance(Merge(parts), role, style);
    }

    /// <summary>
    /// A bracket that wraps nothing taken out with a space beside it, so the paragraph is said exactly
    /// as it would be without the bracket — and its key is the same as without the bracket.
    /// </summary>
    /// <returns>The text before the bracket, and where the text after it starts.</returns>
    private static (string Before, int End) TakenOut(string text, Match match, string before)
    {
        var end = match.Index + match.Length;
        var spaceBefore = match.Index == 0 || text[match.Index - 1] == ' ';
        var spaceAfter = end >= text.Length || text[end] == ' ';

        if (spaceBefore && spaceAfter)
        {
            if (end < text.Length)
                end++;
            else if (before.EndsWith(' '))
                before = before[..^1];
        }

        return (before, end);
    }

    /// <summary>The voice or style a bracket names, which a paragraph may name only once.</summary>
    private static string Setting(string kind, string value, string? already)
    {
        var name = value.Trim();

        if (name.Length == 0)
            throw new RenderException($"[[{kind}:]] names nothing. Write the {(kind == "voice" ? "role from \"cast\"" : "style")} after the colon.");

        return already is null || already == name ? name : throw Twice(kind, already, name);
    }

    private static UtterancePart Part(string kind, string value, Language language, Lexicon lexicon, ICollection<string>? warnings, string written)
    {
        switch (kind)
        {
            case "pause":
                return new PausePart(Pause(value, written));

            case "em":
                return value.Trim().Length == 0
                    ? throw new RenderException($"{written} stresses nothing. Write the word after the colon: [[em:zapisz]].")
                    : new EmphasisPart(lexicon.Find(value, language, warnings), value);

            case "lang":
                {
                    var bar = value.IndexOf('|', StringComparison.Ordinal);

                    if (bar <= 0 || bar == value.Length - 1)
                        throw new RenderException($"{written} needs the language and the words: [[lang:en-US|Page Object]].");

                    var code = value[..bar].Trim();

                    if (!Language.TryParse(code, out var foreign))
                        throw new RenderException($"{written}: '{code}' is not a language code. Write it as \"en-US\", \"de-DE\" or \"en\".");

                    return new LanguagePart(foreign, value[(bar + 1)..]);
                }

            default:
                {
                    var bar = value.IndexOf('|', StringComparison.Ordinal);
                    var format = bar >= 0 ? value[..bar].Trim() : null;
                    var said = bar >= 0 ? value[(bar + 1)..] : value;

                    if (said.Trim().Length == 0)
                        throw new RenderException($"{written} has nothing to say. Write it after the colon.");

                    if (format is not null)
                    {
                        var allowed = kind switch
                        {
                            "date" => DateFormats,
                            "time" => TimeFormats,
                            _ => [],
                        };

                        if (!allowed.Contains(format, StringComparer.Ordinal))
                            throw new RenderException(
                                allowed.Length == 0
                                    ? $"{written}: [[{kind}:...]] takes no format; write [[{kind}:{said}]]."
                                    : $"{written}: '{format}' is not an order for [[{kind}:...]]. It is one of {string.Join(", ", allowed)}.");
                    }

                    return new SayAsPart(kind, format, said);
                }
        }
    }

    /// <summary>A pause in milliseconds: <c>300</c>, <c>300ms</c>, <c>1.5s</c>.</summary>
    internal static int Pause(string value, string written)
    {
        var text = value.Trim().ToLowerInvariant();
        double ms;

        if (text.EndsWith("ms", StringComparison.Ordinal) && double.TryParse(text[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var a))
            ms = a;
        else if (text.EndsWith('s') && double.TryParse(text[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var b))
            ms = b * 1000;
        else if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var c))
            ms = c;
        else
            throw new RenderException($"{written} is not a length. Write milliseconds — [[pause:300]] — or seconds: [[pause:1.5s]].");

        var rounded = (int)Math.Round(ms);

        return rounded is > 0 and <= MaxPauseMs
            ? rounded
            : throw new RenderException($"{written} asks for {rounded} ms. A pause inside a sentence is between 1 and {MaxPauseMs} ms; longer is a hold on the step.");
    }

    /// <summary>What the viewer reads for a bracket that wraps text.</summary>
    private static string Shown(string kind, string value)
    {
        var bar = value.IndexOf('|', StringComparison.Ordinal);

        return kind switch
        {
            "lang" or "at" => bar >= 0 ? value[(bar + 1)..] : value,
            "date" or "time" => bar >= 0 ? value[(bar + 1)..] : value,
            _ => value,
        };
    }

    /// <summary>
    /// A bracket with a colon that is none of the <see cref="Kinds"/>. Read aloud it would be the
    /// brackets and the colon, found only by listening to a finished film — so it stops the run.
    /// </summary>
    private static void Unknown(string text)
    {
        foreach (Match match in AnyColon().Matches(text))
        {
            if (!Kinds.Contains(match.Groups[1].Value, StringComparer.Ordinal))
                throw new RenderException(
                    $"'{match.Value}' is not something the narrator understands. Inside a cue it can be " +
                    $"{string.Join(", ", Kinds.Select(k => $"[[{k}:...]]"))}.");
        }
    }

    /// <summary>
    /// A bracket that did not close where it should — one inside another, or a single closing
    /// bracket. What is left of it would be read aloud, so it stops the run. Brackets without a colon
    /// (a newer Piper's <c>[[ phonemes ]]</c>) are left alone.
    /// </summary>
    private static void Leftover(List<UtterancePart> parts)
    {
        foreach (var plain in parts.OfType<PlainPart>())
        {
            if (Opening().Match(plain.Text) is { Success: true } match)
                throw new RenderException(
                    $"'{match.Value}...' opens a bracket that does not close where it should. Brackets cannot sit inside " +
                    "one another, and each closes with ]].");
        }
    }

    /// <summary>Joins neighbouring prose back together, so a removed bracket leaves one piece and not two.</summary>
    private static List<UtterancePart> Merge(List<UtterancePart> parts)
    {
        var merged = new List<UtterancePart>(parts.Count);

        foreach (var part in parts)
        {
            if (part is PlainPart { Text.Length: 0 })
                continue;

            if (part is PlainPart next && merged.Count > 0 && merged[^1] is PlainPart previous)
                merged[^1] = new PlainPart(previous.Text + next.Text);
            else
                merged.Add(part);
        }

        return merged;
    }

    private static RenderException Twice(string kind, string first, string second)
        => new($"A paragraph names two {(kind == "voice" ? "voices" : "styles")}, '{first}' and '{second}'. Split it into two paragraphs.");

    [GeneratedRegex(@"\[\[(pause|em|spell|lang|date|time|number|ordinal|digits|telephone|version|voice|style|at):([^\[\]]*)\]\]", RegexOptions.CultureInvariant)]
    private static partial Regex Directive();

    [GeneratedRegex(@"\[\[([A-Za-z_-]+):([^\[\]]*)\]\]", RegexOptions.CultureInvariant)]
    private static partial Regex AnyColon();

    [GeneratedRegex(@"\[\[\s*[A-Za-z_-]+:", RegexOptions.CultureInvariant)]
    private static partial Regex Opening();
}

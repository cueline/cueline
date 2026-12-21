using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using Cueline.Artifacts;
using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

internal sealed partial class GoogleSpeechEngine
{
    /// <summary>
    /// The words of a paragraph with when each was said, from the marks Google reached: a mark named
    /// <c>w3</c> is the fourth word. Google says only when a word starts; each one ends where the next
    /// begins (<see cref="WordTimes.Normalize"/>). A mark Google did not reach is left out.
    /// </summary>
    internal static IReadOnlyList<VoiceWord> Words(IReadOnlyList<string> words, IReadOnlyList<(string Mark, double Seconds)> timepoints)
    {
        var found = new List<VoiceWord>(timepoints.Count);

        foreach (var (mark, seconds) in timepoints)
        {
            if (mark.Length > 1 && mark[0] == 'w'
                && int.TryParse(mark.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index)
                && index < words.Count)
            {
                var ms = FfmpegValues.Ms(seconds);

                found.Add(new VoiceWord(words[index], ms, ms));
            }
        }

        return WordTimes.Normalize(found, found.Count == 0 ? 0 : found.Max(w => w.StartMs));
    }

    /// <summary>
    /// A paragraph as SSML with a <c>&lt;mark name="wN"/&gt;</c> before each word, and the words in order;
    /// <c>null</c> when it is too long for one request — a paragraph that has to be split is said
    /// without timings, and its words are estimated.
    /// <para>
    /// Each word of plain text gets a mark of its own. Anything else — a word said by its phonemes, a
    /// date, words in another language — gets one mark before it, and counts as one word: a mark inside
    /// an element Google reads as a whole would be a guess about what it allows.
    /// </para>
    /// </summary>
    internal static MarkedSsml? Marked(SpokenLine line)
    {
        var words = new List<string>();
        var content = new List<object>();

        IEnumerable<object> Text(string text)
        {
            foreach (Match piece in WordOrSpace().Matches(text))
            {
                if (string.IsNullOrWhiteSpace(piece.Value))
                {
                    yield return new XText(piece.Value);
                    continue;
                }

                yield return new XElement("mark", new XAttribute("name", $"w{words.Count}"));
                words.Add(piece.Value);
                yield return new XText(SsmlNodes.XmlSafe(piece.Value));
            }
        }

        IReadOnlyList<SpokenNode> nodes = line.IsText ? [new WordsNode(line.PlainText.Trim())] : line.Nodes;

        foreach (var node in nodes)
        {
            if (node is not (WordsNode or PauseNode) && node.Plain.Trim().Length > 0)
            {
                content.Add(new XElement("mark", new XAttribute("name", $"w{words.Count}")));
                words.Add(node.Plain.Trim());
            }

            content.AddRange(SsmlNodes.Content([node], XNamespace.None, node is WordsNode ? Text : SsmlNodes.Text));
        }

        var ssml = new XElement("speak", content).ToString(SaveOptions.DisableFormatting);

        return Encoding.UTF8.GetByteCount(ssml) <= MaxInputBytes ? new MarkedSsml(ssml, words) : null;
    }

    /// <summary>A paragraph as SSML with a mark before each word, and the words the marks stand for.</summary>
    internal sealed record MarkedSsml(string Ssml, IReadOnlyList<string> Words);

    /// <summary>Google refused a paragraph sent with marks through the beta; it is said without them.</summary>
    private sealed class MarksRefusedException : Exception
    {
    }

    /// <summary>
    /// A paragraph as SSML, in pieces Google takes — whole when it fits in <see cref="MaxInputBytes"/>,
    /// otherwise split between sentences of its text, never inside an element.
    /// </summary>
    internal static IReadOnlyList<string> SsmlChunks(SpokenLine line, string voice)
    {
        var whole = Ssml(line.Nodes);

        if (Encoding.UTF8.GetByteCount(whole) <= MaxInputBytes)
            return [whole];

        // Every node a piece of its own, the text cut at the ends of its sentences.
        var pieces = new List<SpokenNode>();

        foreach (var node in line.Nodes)
        {
            if (node is WordsNode words)
            {
                // The space a split took away is put back between sentences, and nowhere else.
                var sentences = SentenceEnd().Split(words.Text).Where(s => s.Length > 0).ToList();

                pieces.AddRange(sentences.Select((s, i) => new WordsNode(i < sentences.Count - 1 ? s + " " : s)));
            }
            else
                pieces.Add(node);
        }

        return Pack(pieces, Ssml, voice);
    }

    /// <summary>The SSML Google is sent for a paragraph: a <c>speak</c> element, no namespace, nothing else.</summary>
    internal static string Ssml(IReadOnlyList<SpokenNode> nodes)
        => new XElement("speak", SsmlNodes.Content(nodes, XNamespace.None, SsmlNodes.Text))
            .ToString(SaveOptions.DisableFormatting);

    /// <summary>The most text Google takes in one request, counted in UTF-8 bytes.</summary>
    public const int MaxInputBytes = 5000;

    /// <summary>
    /// The paragraph in pieces Google will take: whole, when it fits in <see cref="MaxInputBytes"/>
    /// — which is nearly always — and otherwise split between sentences, each piece said in turn and
    /// the MP3s joined. Counted in bytes, not characters: a Polish or Ukrainian paragraph is up to
    /// twice as long in bytes as it looks, and Google refuses it with a message about the request.
    /// </summary>
    internal static IReadOnlyList<string> Chunks(string text, string voice)
    {
        return Encoding.UTF8.GetByteCount(text) <= MaxInputBytes
            ? [text]
            : Pack([.. SentenceEnd().Split(text).Where(s => s.Length > 0)], sentences => string.Join(' ', sentences), voice);
    }

    /// <summary>
    /// Pieces packed greedily, in order, into as few requests under <see cref="MaxInputBytes"/> as they
    /// fit, each request as <paramref name="render"/> writes it.
    /// </summary>
    private static List<string> Pack<T>(IReadOnlyList<T> pieces, Func<IReadOnlyList<T>, string> render, string voice)
    {
        var chunks = new List<string>();
        var current = new List<T>();

        foreach (var piece in pieces)
        {
            if (Encoding.UTF8.GetByteCount(render([piece])) > MaxInputBytes)
                throw new RenderException(
                    $"A sentence for voice '{voice}' is too long for Google Text-to-Speech, which takes at most " +
                    $"{MaxInputBytes} bytes in one request. Split it into shorter sentences.");

            if (current.Count > 0 && Encoding.UTF8.GetByteCount(render([.. current, piece])) > MaxInputBytes)
            {
                chunks.Add(render(current));
                current.Clear();
            }

            current.Add(piece);
        }

        if (current.Count > 0)
            chunks.Add(render(current));

        return chunks;
    }

    /// <summary>A run of whitespace, or a run of anything else — a word with its punctuation.</summary>
    [GeneratedRegex(@"\s+|\S+", RegexOptions.CultureInvariant)]
    private static partial Regex WordOrSpace();

    /// <summary>Whitespace after the end of a sentence — where a long paragraph may be cut.</summary>
    [GeneratedRegex(@"(?<=[.!?…。])\s+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceEnd();
}

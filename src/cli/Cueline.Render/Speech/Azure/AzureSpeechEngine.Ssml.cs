using System.Globalization;
using System.Xml.Linq;

using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

internal sealed partial class AzureSpeechEngine
{
    /// <summary>
    /// The SSML for one paragraph. Built as XML rather than glued together as text, so an ampersand
    /// or an angle bracket in a sentence is a character to say and not a request Azure refuses.
    /// <para>
    /// A line break inside a paragraph is a short pause. The rate goes in a prosody element and the
    /// style in <c>mstts:express-as</c>, only when the project chose them.
    /// </para>
    /// </summary>
    internal static string Ssml(string text, VoiceChoice voice, Language language)
        => Speak(Lines(text.Trim()), voice, language);

    /// <summary>
    /// The SSML for a paragraph made ready for Azure. Text alone is exactly what
    /// <see cref="Ssml(string, VoiceChoice, Language)"/> makes of it; a lexicon word or a bracket becomes
    /// the element Azure has for it.
    /// </summary>
    internal static string Ssml(SpokenLine line, VoiceChoice voice, Language language)
    {
        if (line.IsText)
            return Ssml(line.PlainText, voice, language);

        var nodes = Trimmed(line.Nodes);

        return Speak(SsmlNodes.Content(nodes, Ns, Lines), voice, language);
    }

    private static readonly XNamespace Ns = "http://www.w3.org/2001/10/synthesis";

    /// <summary>Text, with a line break inside a paragraph as a short pause.</summary>
    private static List<object> Lines(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var content = new List<object>();

        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                content.Add(new XElement(Ns + "break", new XAttribute("time", "600ms")));

            content.Add(new XText(SsmlNodes.XmlSafe(lines[i])));
        }

        return content;
    }

    /// <summary>The paragraph without the space at its very start and end, as plain text is trimmed.</summary>
    private static List<SpokenNode> Trimmed(IReadOnlyList<SpokenNode> nodes)
    {
        var list = nodes.ToList();

        if (list.Count > 0 && list[0] is WordsNode first)
            list[0] = first with { Text = first.Text.TrimStart() };

        if (list.Count > 0 && list[^1] is WordsNode last)
            list[^1] = last with { Text = last.Text.TrimEnd() };

        return list;
    }

    private static string Speak(List<object> content, VoiceChoice voice, Language language)
    {
        XNamespace ns = Ns;
        XNamespace mstts = "https://www.w3.org/2001/mstts";
        XNamespace xml = XNamespace.Xml;

        object inner = voice.Rate is { } rate
            ? new XElement(ns + "prosody", new XAttribute("rate", Rate(rate)), content)
            : content;

        if (voice.Style is { } style)
            inner = new XElement(mstts + "express-as", new XAttribute("style", style), inner);

        var speak = new XElement(
            ns + "speak",
            new XAttribute("version", "1.0"),
            new XAttribute(XNamespace.Xmlns + "mstts", mstts),
            new XAttribute(xml + "lang", VoiceInfo.LocaleOf(voice.Voice, language)),
            new XElement(ns + "voice", new XAttribute("name", voice.Voice), inner));

        return speak.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>
    /// Azure takes a percentage as written; a multiplier is passed as a number, which Azure also
    /// reads as a multiplier of the voice's own pace.
    /// </summary>
    private static string Rate(string rate)
    {
        var text = rate.Trim();

        if (text.EndsWith('%'))
            return text.StartsWith('-') || text.StartsWith('+') ? text : $"+{text}";

        return SpeechRate.Multiplier(text).ToString("0.###", CultureInfo.InvariantCulture);
    }
}

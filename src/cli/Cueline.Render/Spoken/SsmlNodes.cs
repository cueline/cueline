using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Cueline.Render.Spoken;

/// <summary>
/// A paragraph as the SSML elements both Azure and Google read — <c>sub</c>, <c>phoneme</c>,
/// <c>say-as</c>, <c>lang</c>, <c>break</c>, <c>emphasis</c> — built as XML, so a character in the
/// text is always a character to say and never markup.
/// </summary>
internal static class SsmlNodes
{
    /// <summary>The content of a paragraph, in namespace <paramref name="ns"/>.</summary>
    /// <param name="nodes">The paragraph.</param>
    /// <param name="ns">The SSML namespace, or <see cref="XNamespace.None"/> for none.</param>
    /// <param name="text">How to write a piece of plain text — Azure turns a line break into a pause.</param>
    public static List<object> Content(IReadOnlyList<SpokenNode> nodes, XNamespace ns, Func<string, IEnumerable<object>> text)
    {
        var content = new List<object>();

        foreach (var node in nodes)
            content.AddRange(Node(node, ns, text));

        return content;
    }

    private static IEnumerable<object> Node(SpokenNode node, XNamespace ns, Func<string, IEnumerable<object>> text)
        => node switch
        {
            WordsNode words => text(words.Text),
            AliasNode alias => [new XElement(ns + "sub", new XAttribute("alias", XmlSafe(alias.Say)), XmlSafe(alias.Written))],
            PhonemeNode phoneme => [Phoneme(phoneme, ns)],
            SayAsNode sayAs => [sayAs.Format is null
                ? new XElement(ns + "say-as", new XAttribute("interpret-as", sayAs.InterpretAs), XmlSafe(sayAs.Text))
                : new XElement(ns + "say-as", new XAttribute("interpret-as", sayAs.InterpretAs), new XAttribute("format", sayAs.Format), XmlSafe(sayAs.Text))],
            LanguageNode language => [new XElement(
                ns + "lang", new XAttribute(XNamespace.Xml + "lang", language.Language.Value), Content(language.Inner, ns, text))],
            PauseNode pause => [new XElement(ns + "break", new XAttribute("time", string.Create(CultureInfo.InvariantCulture, $"{pause.Ms}ms")))],
            EmphasisNode emphasis => [new XElement(ns + "emphasis", new XAttribute("level", "moderate"), Content(emphasis.Inner, ns, text))],
            _ => throw new InvalidOperationException($"Unknown piece of a paragraph: {node.GetType().Name}."),
        };

    /// <summary>A word said by its sounds, as the <c>phoneme</c> element every engine that reads one is sent.</summary>
    public static XElement Phoneme(PhonemeNode phoneme, XNamespace ns)
        => new(ns + "phoneme", new XAttribute("alphabet", "ipa"), new XAttribute("ph", XmlSafe(phoneme.Ipa)), XmlSafe(phoneme.Written));

    /// <summary>A piece of plain text as XML, with what XML cannot hold left out.</summary>
    public static IEnumerable<object> Text(string text) => [new XText(XmlSafe(text))];

    /// <summary>
    /// The text without characters XML cannot hold — a stray control character pasted into a story
    /// would otherwise make the SSML impossible to write, and the render would stop on it.
    /// </summary>
    public static string XmlSafe(string text)
        => text.Any(c => !XmlConvert.IsXmlChar(c) && !char.IsSurrogate(c))
            ? new string([.. text.Where(c => XmlConvert.IsXmlChar(c) || char.IsSurrogate(c))])
            : text;
}

using System.Text.RegularExpressions;

namespace Cueline.Tests;

/// <summary>
/// One file of the reference site in <c>test/site</c>, read into its tags: enough of an HTML reader to
/// check links, ids and nesting without a parser package. Comments and the text inside
/// <c>&lt;script&gt;</c> and <c>&lt;style&gt;</c> are left out, as a browser leaves them out of the markup.
/// </summary>
internal sealed partial record SitePage(string Path, string Text, IReadOnlyList<SitePage.Tag> Tags)
{
    /// <summary>Elements that never have a closing tag.</summary>
    public static readonly IReadOnlySet<string> Void = new HashSet<string>(StringComparer.Ordinal)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr",
    };

    /// <summary>The folder of the site in the source tree.</summary>
    public static string Root => System.IO.Path.Combine(SourceTree.Root, "test", "site");

    /// <summary>Every HTML page of the site.</summary>
    public static IReadOnlyList<SitePage> All()
        => [.. Directory.GetFiles(Root, "*.html", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(Read)];

    /// <summary>Reads one page.</summary>
    public static SitePage Read(string path)
    {
        var text = File.ReadAllText(path);
        var markup = RawText().Replace(Comment().Replace(text, string.Empty), "<$1$2></$1>");
        var tags = TagPattern().Matches(markup)
            .Select(m => new Tag(
                m.Groups["name"].Value.ToLowerInvariant(),
                m.Groups["close"].Success,
                AttributePattern().Matches(m.Groups["attributes"].Value)
                    .ToDictionary(a => a.Groups["key"].Value.ToLowerInvariant(), a => a.Groups["value"].Value, StringComparer.Ordinal)))
            .ToList();

        return new SitePage(path, text, tags);
    }

    /// <summary>Every id on the page.</summary>
    public IEnumerable<string> Ids => Tags.Where(t => !t.Closing && t.Attributes.ContainsKey("id")).Select(t => t.Attributes["id"]);

    /// <summary>The attributes that hold an address the page links to or loads.</summary>
    private static readonly string[] Addresses = ["href", "src", "action"];

    /// <summary>Every address the page links to or loads: href and src.</summary>
    public IEnumerable<string> References => Tags.Where(t => !t.Closing)
        .SelectMany(t => Addresses.Where(t.Attributes.ContainsKey).Select(k => t.Attributes[k]));

    /// <summary>One opening or closing tag, with its attributes.</summary>
    public sealed record Tag(string Name, bool Closing, IReadOnlyDictionary<string, string> Attributes);

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex("<(script|style)([^>]*)>.*?</\\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex RawText();

    [GeneratedRegex("<(?<close>/)?(?<name>[a-zA-Z][a-zA-Z0-9-]*)(?<attributes>[^>]*)>")]
    private static partial Regex TagPattern();

    [GeneratedRegex("(?<key>[a-zA-Z][a-zA-Z0-9:-]*)(?:=\"(?<value>[^\"]*)\")?")]
    private static partial Regex AttributePattern();
}

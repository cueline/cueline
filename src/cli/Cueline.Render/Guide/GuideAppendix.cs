using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Cueline.Render;

/// <summary>
/// Hand-written material added to the end of a story's written guide on every render.
/// <para>
/// The guide is made from the film's steps, and its folder is written anew on every render — so
/// anything typed into <c>guide.md</c> or <c>guide.html</c> by hand is gone after the next one. What a
/// project wants to say beyond the steps (background, a checklist, links to more help) lives instead
/// in a Markdown file of its own, committed with the stories, and Cueline adds it to the end of
/// <c>guide.md</c>, <c>guide.html</c> and every <c>--export</c> page each time:
/// </para>
/// <code>
/// .cueline/assets/guides/&lt;slug&gt;.&lt;language&gt;.md   one language, e.g. booking-a-stay.pl.md
/// .cueline/assets/guides/&lt;slug&gt;.md              every language without a file of its own
/// </code>
/// <para>
/// <c>{assets}</c> follows <c>paths.assets</c> in <c>cueline.json</c>. No file, no appendix.
/// </para>
/// </summary>
internal static partial class GuideAppendix
{
    /// <summary>The folder below <c>{assets}</c> the appendix files are kept in.</summary>
    public const string FolderName = "guides";

    /// <summary>
    /// The appendix for one story in one language — its own language's file first, then the file for
    /// every language — or <c>null</c> when the project has none.
    /// </summary>
    /// <param name="folder">The folder the appendix files are in, or <c>null</c> for none.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">The guide's language.</param>
    public static string? Read(string? folder, StorySlug slug, Language language)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            return null;

        foreach (var name in new[] { $"{slug}.{language}.md", $"{slug}.md" })
        {
            var path = Path.Combine(folder, name);

            if (!File.Exists(path))
                continue;

            var text = File.ReadAllText(path).ReplaceLineEndings("\n").Trim();

            return text.Length == 0 ? null : text;
        }

        return null;
    }

    /// <summary>
    /// The appendix as HTML for <c>guide.html</c>: headings, paragraphs, lists, code blocks, bold,
    /// italics, inline code, links and pictures. Everything else in the file is shown as text, never
    /// as markup, so the page stays one plain file that opens anywhere.
    /// </summary>
    /// <param name="markdown">The appendix as written.</param>
    public static string ToHtml(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);

        var page = new AppendixHtml();

        foreach (var raw in markdown.ReplaceLineEndings("\n").Split('\n'))
            page.Add(raw);

        return page.Finish();
    }

    /// <summary>One line's own markup: code first, so nothing inside backticks is read as markup.</summary>
    internal static string Inline(string text)
    {
        var html = new StringBuilder();
        var at = 0;

        foreach (Match span in CodeSpan().Matches(text))
        {
            html.Append(Emphasis(text[at..span.Index]))
                .Append("<code>").Append(WebUtility.HtmlEncode(span.Groups[1].Value)).Append("</code>");
            at = span.Index + span.Length;
        }

        return html.Append(Emphasis(text[at..])).ToString();
    }

    private static string Emphasis(string text)
    {
        var html = WebUtility.HtmlEncode(text);

        html = Picture().Replace(html, m => $"<img src=\"{Address(m.Groups[2].Value)}\" alt=\"{m.Groups[1].Value}\" loading=\"lazy\">");
        html = Link().Replace(html, m => $"<a href=\"{Address(m.Groups[2].Value)}\">{m.Groups[1].Value}</a>");
        html = Bold().Replace(html, "<strong>$1</strong>");
        html = Italic().Replace(html, "<em>$1</em>");

        return html;
    }

    /// <summary>A link or picture address, already encoded; a script address is dropped.</summary>
    private static string Address(string encoded)
        => WebUtility.HtmlDecode(encoded).TrimStart().StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
            ? "#"
            : encoded;

    [GeneratedRegex(@"^(#{1,6})\s+(.+)$")]
    internal static partial Regex Heading();

    [GeneratedRegex(@"^\s*[-*+]\s+(.+)$")]
    internal static partial Regex Bullet();

    [GeneratedRegex(@"^\s*\d+[.)]\s+(.+)$")]
    internal static partial Regex Numbered();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex CodeSpan();

    [GeneratedRegex(@"!\[([^\]]*)\]\(([^)\s]+)\)")]
    private static partial Regex Picture();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@"(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])")]
    private static partial Regex Italic();
}

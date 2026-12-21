using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Cueline.Render;

/// <summary>
/// A guide appendix turned into HTML line by line (see <see cref="GuideAppendix.ToHtml"/>): it keeps the
/// paragraph, list or code block open so far, and closes it when a line starts something else.
/// </summary>
internal sealed class AppendixHtml
{
    private const string Fence = "```";

    private readonly StringBuilder _html = new();
    private readonly List<string> _paragraph = [];
    private string? _list;
    private StringBuilder? _code;

    /// <summary>Adds one line of the Markdown, as written.</summary>
    public void Add(string raw)
    {
        var line = raw.TrimEnd();

        if (_code is not null)
            AddToCode(raw, line);
        else if (line.TrimStart().StartsWith(Fence, StringComparison.Ordinal))
            Open(code: true);
        else if (line.Length == 0)
            Open(code: false);
        else if (GuideAppendix.Heading().Match(line) is { Success: true } heading)
            AddHeading(heading);
        else if (!TryAddListItem(line))
        {
            CloseList();
            _paragraph.Add(line.Trim());
        }
    }

    /// <summary>The page, with whatever is still open closed.</summary>
    public string Finish()
    {
        if (_code is not null)
            AppendCode();

        CloseParagraph();
        CloseList();

        return _html.ToString();
    }

    private void AddToCode(string raw, string line)
    {
        if (line.TrimStart().StartsWith(Fence, StringComparison.Ordinal))
        {
            AppendCode();
            _code = null;
        }
        else
        {
            _code!.Append(_code.Length == 0 ? string.Empty : "\n").Append(raw);
        }
    }

    /// <summary>Ends the paragraph and the list; a fence opens a code block after them.</summary>
    private void Open(bool code)
    {
        CloseParagraph();
        CloseList();

        if (code)
            _code = new StringBuilder();
    }

    private void AddHeading(Match heading)
    {
        CloseParagraph();
        CloseList();

        // The guide's own title is h1 and its chapters h2, so the appendix starts at h2 too.
        var level = Math.Clamp(heading.Groups[1].Length + 1, 2, 6);

        _html.Append("<h").Append(level).Append('>').Append(GuideAppendix.Inline(heading.Groups[2].Value.Trim()))
            .Append("</h").Append(level).Append(">\n");
    }

    private bool TryAddListItem(string line)
    {
        var bullet = GuideAppendix.Bullet().Match(line);
        var item = bullet.Success ? bullet : GuideAppendix.Numbered().Match(line);

        if (!item.Success)
            return false;

        CloseParagraph();

        var kind = bullet.Success ? "ul" : "ol";

        if (_list != kind)
        {
            CloseList();
            _html.Append('<').Append(kind).Append(">\n");
            _list = kind;
        }

        _html.Append("<li>").Append(GuideAppendix.Inline(item.Groups[1].Value)).Append("</li>\n");

        return true;
    }

    private void AppendCode()
        => _html.Append("<pre><code>").Append(WebUtility.HtmlEncode(_code!.ToString())).Append("</code></pre>\n");

    private void CloseParagraph()
    {
        if (_paragraph.Count == 0)
            return;

        _html.Append("<p>").Append(GuideAppendix.Inline(string.Join(" ", _paragraph))).Append("</p>\n");
        _paragraph.Clear();
    }

    private void CloseList()
    {
        if (_list is null)
            return;

        _html.Append("</").Append(_list).Append(">\n");
        _list = null;
    }
}

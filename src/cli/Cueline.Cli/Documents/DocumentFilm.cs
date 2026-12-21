using System.Text;
using System.Text.RegularExpressions;

namespace Cueline.Cli.Documents;

/// <summary>
/// A Markdown document read as a film: its <c>#</c> heading is the film's title, each <c>##</c>
/// section a board, the list items on it the points that appear one by one, and the paragraphs
/// under it what the narrator says. A line <c>&lt;!-- scene: file.html --&gt;</c> in a section shows
/// that page instead of the board Cueline draws.
/// <para>
/// Why Markdown: it is what a person who does not program already writes — notes, a plan, a
/// strategy — and the film then says what the document says, with no second text to keep in step.
/// Text before the first <c>##</c> is said over a board carrying only the title.
/// </para>
/// </summary>
/// <param name="Title">The film's title.</param>
/// <param name="Sections">The boards, in order.</param>
internal sealed partial record DocumentFilm(string Title, IReadOnlyList<DocumentSection> Sections)
{
    /// <summary>Reads a document.</summary>
    /// <param name="text">The Markdown.</param>
    /// <param name="name">What to call it in a message: its file name.</param>
    /// <exception cref="CuelineException">The document has no title or no section.</exception>
    public static DocumentFilm Parse(string text, string name)
    {
        ArgumentNullException.ThrowIfNull(text);

        string? title = null;
        var sections = new List<DocumentSection>();
        string? heading = null;
        string? scene = null;
        var points = new List<string>();
        var said = new StringBuilder();
        var opened = false;
        var fenced = false;

        void Close()
        {
            if (!opened)
                return;

            sections.Add(new DocumentSection(heading, [.. points], Plain(said.ToString()), scene));
            heading = null;
            scene = null;
            points.Clear();
            said.Clear();
        }

        foreach (var raw in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = raw.Trim();

            if (line.StartsWith("```", StringComparison.Ordinal))
            {
                fenced = !fenced;
                continue;
            }

            if (fenced || line.Length == 0)
                continue;

            if (SceneLine().Match(line) is { Success: true } named)
            {
                scene = named.Groups["file"].Value.Trim();
                opened = true;
                continue;
            }

            if (line.StartsWith("<!--", StringComparison.Ordinal))
                continue;

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Close();
                heading = Inline(line[3..]);
                opened = true;
                continue;
            }

            if (line.StartsWith("# ", StringComparison.Ordinal) && title is null)
            {
                title = Inline(line[2..]);
                continue;
            }

            if (line.StartsWith('#'))
            {
                // A deeper heading reads as a point of the board it is on.
                points.Add(Inline(line.TrimStart('#')));
                opened = true;
                continue;
            }

            if (ListItem().Match(line) is { Success: true } item)
            {
                points.Add(Inline(item.Groups["text"].Value));
                opened = true;
                continue;
            }

            said.Append(' ').Append(Inline(line.TrimStart('>').Trim()));
            opened = true;
        }

        Close();

        if (title is null)
            throw new CuelineException($"'{name}' has no title: start it with a line such as '# Our marketing strategy'.");

        if (sections.Count == 0)
            throw new CuelineException($"'{name}' has nothing to show: give it at least one section, a line such as '## Who we sell to'.");

        return new DocumentFilm(title, sections);
    }

    /// <summary>Markdown's inline marks taken off: emphasis, code, links (their text kept).</summary>
    internal static string Inline(string text)
    {
        var plain = Link().Replace(text, "${text}");
        plain = Marks().Replace(plain, string.Empty);

        return Spaces().Replace(plain, " ").Trim();
    }

    private static string Plain(string text) => Spaces().Replace(text, " ").Trim();

    [GeneratedRegex(@"^<!--\s*scene\s*:\s*(?<file>[^>]+?)\s*-->$", RegexOptions.IgnoreCase)]
    private static partial Regex SceneLine();

    [GeneratedRegex(@"^(?:[-*+]|\d+[.)])\s+(?<text>.+)$")]
    private static partial Regex ListItem();

    [GeneratedRegex(@"!?\[(?<text>[^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"\*\*|__|`|(?<!\w)[*_](?=\S)|(?<=\S)[*_](?!\w)")]
    private static partial Regex Marks();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}

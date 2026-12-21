using System.Globalization;
using System.Text;

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// The guide as a page of a documentation site: MkDocs, Docusaurus or DocFX — what
/// <c>cueline render --export</c> writes beside <c>guide.md</c>.
/// </summary>
internal sealed partial class Guide
{
    /// <summary>MkDocs (Material): YAML front matter, <c>!!! note</c> admonitions.</summary>
    public const string MkDocs = "mkdocs";

    /// <summary>Docusaurus: front matter with an <c>id</c>, <c>:::note</c> admonitions, MDX-safe text.</summary>
    public const string Docusaurus = "docusaurus";

    /// <summary>DocFX: front matter with a <c>uid</c>, <c>&gt; [!NOTE]</c> alerts.</summary>
    public const string DocFx = "docfx";

    /// <summary>Every documentation site the guide can be exported for.</summary>
    public static IReadOnlyList<string> ExportFlavours { get; } = [MkDocs, Docusaurus, DocFx];

    /// <summary>
    /// What the export for one site is called, beside <c>guide.md</c>: <c>guide.mkdocs.md</c> — for a
    /// film with a folder of its own; see <see cref="GuideFiles.Export"/>.
    /// </summary>
    public static string ExportFileName(string flavour) => GuideFiles.Default.Export(flavour);

    /// <summary>
    /// The exports a command line asked for, checked: <c>"mkdocs"</c>, <c>"mkdocs,docfx"</c>. Read before
    /// anything is played or cut, so a misspelt site stops the run at once rather than after it.
    /// </summary>
    /// <exception cref="RenderException">A site Cueline cannot export for.</exception>
    public static IReadOnlyList<string> Flavours(IEnumerable<string>? asked)
    {
        var flavours = new List<string>();

        foreach (var name in (asked ?? []).SelectMany(a => a.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
        {
            var flavour = name.ToLowerInvariant();

            if (!ExportFlavours.Contains(flavour))
                throw new RenderException(
                    $"There is no export for \"{name}\". Cueline exports the guide for {string.Join(", ", ExportFlavours)}.");

            if (!flavours.Contains(flavour))
                flavours.Add(flavour);
        }

        return flavours;
    }

    /// <summary>
    /// The guide as one documentation site's page, from a film's plan — without touching the film,
    /// like <see cref="Page(FilmPlan, StepsDocument, string)"/>.
    /// </summary>
    public static string Export(string flavour, FilmPlan plan, StepsDocument steps, string language)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(steps);

        return Export(Flavours([flavour])[0], From(plan), steps, language);
    }

    /// <summary>
    /// Writes one site's page.
    /// <para>
    /// The same steps, words, numbers and pictures as <c>guide.md</c>, with what the site expects
    /// around them: front matter with the title, a note that the page is generated, and an anchor
    /// before every step — <see cref="Anchor"/>, written as <c>&lt;a id="…"&gt;&lt;/a&gt;</c>, which
    /// all three read as it is and none needs an extension for. A "?" button in the application links
    /// to <c>&lt;page&gt;#&lt;anchor&gt;</c>.
    /// </para>
    /// <para>
    /// Pictures are named relative to the page (<c>frames/step-03.png</c>; <c>./frames/…</c> for
    /// Docusaurus, which resolves only those), so the page and its <c>frames</c> folder are copied
    /// into the site together — as <c>docs/guides/&lt;slug&gt;/index.md</c>, say.
    /// </para>
    /// </summary>
    private static string Export(string flavour, IReadOnlyList<GuideStep> order, StepsDocument steps, string language)
    {
        var title = steps.Titles.GetValueOrDefault(language, steps.Slug);
        var text = flavour == Docusaurus ? (Func<string, string>)Mdx : static t => t;
        var page = new StringBuilder();

        page.Append("---\n");

        switch (flavour)
        {
            case Docusaurus:
                page.Append("id: ").Append(Yaml(steps.Slug)).Append('\n');
                break;
            case DocFx:
                page.Append("uid: ").Append(Yaml(steps.Slug)).Append('\n');
                break;
        }

        page.Append("title: ").Append(Yaml(title)).Append('\n')
            .Append("---\n\n");

        // Docusaurus shows the title from the front matter as the page's heading; the other two need it written.
        if (flavour != Docusaurus)
            page.Append("# ").Append(title).Append("\n\n");

        // The page's language as the steps.json it is written from names it, checked when that was read.
        page.Append(Note(flavour, Notice(Language.Parse(language), steps.Slug)));

        var pictures = flavour == Docusaurus ? "./" : string.Empty;

        foreach (var (frame, chapter, paragraphs, written) in Walk(order, steps, language))
        {
            if (chapter is not null)
                page.Append("\n## ").Append(text(chapter)).Append('\n');

            if (paragraphs.Count == 0)
                continue;

            page.Append("\n<a id=\"").Append(Anchor(steps, frame.N)).Append("\"></a>\n\n")
                .Append("**").Append(written.ToString(CultureInfo.InvariantCulture)).Append(".** ")
                .Append(string.Join("\n\n", paragraphs.Select(text))).Append('\n');

            if (frame.Pictures is not { } picture)
                continue;

            var alt = Alt(text(Shorten(paragraphs[0])));

            page.Append("\n![").Append(alt).Append("](").Append(pictures).Append(picture.Screen).Append(")\n");

            if (picture.Control is { } control)
                page.Append("\n![").Append(alt).Append("](").Append(pictures).Append(control).Append(")\n");
        }

        return page.ToString();
    }

    /// <summary>The note at the head of the page, in each site's own way of writing one.</summary>
    private static string Note(string flavour, string notice) => flavour switch
    {
        MkDocs => $"!!! note\n    {notice}\n",
        Docusaurus => $":::note\n\n{Mdx(notice)}\n\n:::\n",
        _ => $"> [!NOTE]\n> {notice}\n",
    };

    /// <summary>What the note says: where the page comes from, so nobody edits it by hand and loses the edit.</summary>
    private static string Notice(Language language, string slug) => language.Primary switch
    {
        "pl" => $"Strona napisana przez Cueline z historii `{slug}`. Zmiany wprowadzone tutaj zastąpi następny render.",
        _ => $"Written by Cueline from the story `{slug}`. Changes made here are replaced by the next render.",
    };

    /// <summary>
    /// Text Docusaurus reads as MDX, where a brace opens an expression and an angle bracket a component —
    /// so a narration that mentions <c>{id}</c> or <c>&lt;input&gt;</c> would stop the site's build.
    /// </summary>
    private static string Mdx(string text)
        => text.Replace("{", "\\{", StringComparison.Ordinal)
            .Replace("}", "\\}", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal);

    /// <summary>A picture's alternative text, on one line and without brackets that would close it early.</summary>
    private static string Alt(string text)
        => text.Replace('\n', ' ').Replace("[", "\\[", StringComparison.Ordinal).Replace("]", "\\]", StringComparison.Ordinal);

    /// <summary>A YAML string, quoted, so a title with a colon or a quote stays one value.</summary>
    private static string Yaml(string text)
        => "\"" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
}

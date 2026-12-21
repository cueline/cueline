namespace Cueline.Artifacts;

/// <summary>
/// What a film's guide is called: its page, the page as HTML, the folder of its pictures and the
/// stem of its exports for documentation sites.
/// <para>
/// A film with a folder of its own keeps the plain guide names — <c>guide.md</c>,
/// <c>guide.html</c>, <c>frames/</c>. Films that share a folder name their guides after themselves —
/// <c>15-settings-en.guide.md</c>, <c>15-settings-en.frames/</c> — or the second would overwrite the
/// first's.
/// </para>
/// </summary>
/// <param name="Page">The Markdown page.</param>
/// <param name="Html">The same page as HTML.</param>
/// <param name="Frames">The folder of the step pictures, beside the page.</param>
/// <param name="ExportStem">What an export is named from: <c>&lt;stem&gt;.mkdocs.md</c>.</param>
internal sealed record GuideFiles(string Page, string Html, string Frames, string ExportStem)
{
    /// <summary>The names in a folder of the film's own: <c>guide.md</c>, <c>guide.html</c>, <c>frames/</c>.</summary>
    public static GuideFiles Default { get; } = new("guide.md", "guide.html", FramesFolder, "guide");

    /// <summary>The folder of the step pictures of a film with a folder of its own.</summary>
    public const string FramesFolder = "frames";

    /// <summary>The names after a film that shares its folder: <c>&lt;film&gt;.guide.md</c>, <c>&lt;film&gt;.frames/</c>.</summary>
    /// <param name="film">The film's name without the extension.</param>
    public static GuideFiles After(string film)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(film);

        return new($"{film}.guide.md", $"{film}.guide.html", $"{film}.frames", $"{film}.guide");
    }

    /// <summary>What the export for one documentation site is called: <c>guide.mkdocs.md</c>.</summary>
    public string Export(string flavour) => $"{ExportStem}.{flavour}.md";
}

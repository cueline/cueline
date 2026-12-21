namespace Cueline.Artifacts;

/// <summary>
/// The page that lists every film, made by <c>cueline index</c> and refreshed after every cut:
/// <c>"index": { "title": { "en": "Help films" }, "search": true }</c>.
/// <para>
/// A line may change what its own tab shows — <c>"show"</c>, <c>"extra"</c>, and its tab's
/// <c>"title"</c> and <c>"intro"</c>; where the page goes and whether it has a search box are one for
/// the whole page.
/// </para>
/// </summary>
internal sealed record IndexEntry
{
    /// <summary>
    /// Where the page is written, relative to the project or absolute, or <c>null</c> for
    /// <c>index.html</c> in the films folder.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>The page's title, per language; in a line, the name of the line's tab.</summary>
    public Dictionary<string, string> Title { get; init; } = [];

    /// <summary>A paragraph under the title, per language; in a line, a paragraph over the line's tab.</summary>
    public Dictionary<string, string> Intro { get; init; } = [];

    /// <summary>Whether the page has a search box. On unless turned off.</summary>
    public bool Search { get; init; } = true;

    /// <summary>What the page shows of every film. See <see cref="IndexShowEntry"/>.</summary>
    public IndexShowEntry Show { get; init; } = new();

    /// <summary>More files listed on the page, a section each: documents, downloads.</summary>
    public IndexExtraEntry[] Extra { get; init; } = [];
}

namespace Cueline.Artifacts;

/// <summary>
/// The written guide made beside every film: <c>"guide": { "html": true }</c>.
/// <para>
/// <c>guide.md</c> is always written — it is what the conformance suite holds every renderer to.
/// <c>guide.html</c> beside it is the same page for a browser, and a project that publishes the
/// Markdown some other way can turn it off.
/// </para>
/// </summary>
internal sealed record GuideEntry
{
    /// <summary>Whether <c>guide.html</c> is written beside <c>guide.md</c>. On unless turned off.</summary>
    public bool Html { get; init; } = true;
}

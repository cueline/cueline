namespace Cueline.Artifacts;

/// <summary>
/// The agenda slate: <c>"look": { "agenda": { "seconds": 6, "heading": { "pl": "Co zobaczymy" } } }</c>.
/// </summary>
internal sealed record AgendaLookEntry
{
    /// <summary>
    /// How long the slate stays up when its step does not say, in seconds. Narration longer than this
    /// keeps it up longer.
    /// </summary>
    public double Seconds { get; init; } = 6;

    /// <summary>
    /// A project's own HTML for the slate, relative to the project, or <c>null</c> for the one Cueline
    /// ships. <c>{heading}</c>, <c>{items}</c>, <c>{title}</c> and <c>{language}</c> are replaced.
    /// </summary>
    public string? Page { get; init; }

    /// <summary>
    /// The heading, per language. Left out, "What we will see" in English and "Co zobaczymy" in Polish;
    /// any other language falls back to the English one.
    /// </summary>
    public Dictionary<string, string> Heading { get; init; } = [];

    /// <summary>
    /// The heading of a "What's new" film's slate, per language, with <c>{version}</c> for the
    /// release. Left out, "What's new in {version}" and "Nowości w wersji {version}".
    /// </summary>
    public Dictionary<string, string> WhatsNew { get; init; } = [];
}

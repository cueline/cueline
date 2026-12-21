namespace Cueline.Artifacts;

/// <summary>
/// What a machine has to have before it makes this project's films: <c>"requires": { "fonts": ["Inter"] }</c>.
/// <para>
/// Said up front so a missing font is found by <c>cueline doctor</c>, not by watching a title card
/// drawn in a fallback face.
/// </para>
/// </summary>
internal sealed record RequiresEntry
{
    /// <summary>The font families the project's pages and cards are drawn in.</summary>
    public string[] Fonts { get; init; } = [];
}

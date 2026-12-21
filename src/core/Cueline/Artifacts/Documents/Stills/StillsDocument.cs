namespace Cueline.Artifacts;

/// <summary>
/// The still pictures a frames-only run took for the written guide, step by step.
/// <para>
/// What <c>cueline render --frames-only</c> writes the guide from instead of a film. Each step that
/// played is here, in the order it played; a step skipped by its condition is not, exactly as it has
/// no place in a film's timeline either.
/// </para>
/// </summary>
internal sealed record StillsDocument(
    string Cueline,
    IReadOnlyList<StillEntry> Steps)
{
    /// <summary>Name this file always has, in the run's own folder — beside where a timeline would be.</summary>
    public const string FileName = "stills.json";
}

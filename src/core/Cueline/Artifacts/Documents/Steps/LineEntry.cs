namespace Cueline.Artifacts;

/// <summary>
/// What a step says in one language. A missing key means the step says nothing in that language —
/// which is a real state, not missing data.
/// </summary>
internal sealed record LineEntry(
    string? Chapter,
    IReadOnlyList<string>? Cues);

namespace Cueline.Artifacts;

/// <summary>One step of the film, as the index lists and searches it.</summary>
/// <param name="N">Which step.</param>
/// <param name="Chapter">The chapter it opens, in the film's language, or absent.</param>
/// <param name="Narration">What is said over it, paragraph by paragraph, or absent.</param>
/// <param name="StartMs">Where it starts in the finished film, or absent when the cut left it out.</param>
/// <param name="Frame">The guide's picture of it, or absent.</param>
internal sealed record FilmManifestStep(
    int N,
    string? Chapter,
    IReadOnlyList<string>? Narration,
    int? StartMs,
    string? Frame);

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// What came of speaking a story — and what it cost. The counts are the point of the cache: a run
/// that says "47 clips, 41 already said" is a run that called a paid service six times.
/// </summary>
internal sealed record NarrationResult(VoiceDocument Voice, int Cached, int Spoken, int Characters)
{
    /// <summary>
    /// What the narrator could not say the way the lexicon or a bracket asked — a foreign word read in
    /// the sentence's language, a pause the engine cannot make — each said once.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

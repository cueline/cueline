namespace Cueline.Artifacts;

/// <summary>One language's narration, step by step.</summary>
internal sealed record VoiceLanguage(
    string Voice,
    IReadOnlyList<VoiceStepEntry> Steps)
{
    /// <summary>
    /// Every engine and voice that reads in this language — the language's own and any from the cast — which
    /// the finished film names when it says its narration is AI-generated.
    /// </summary>
    public IReadOnlyList<VoiceNarrator>? Narrators { get; init; }
}

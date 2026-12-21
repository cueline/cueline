namespace Cueline.Artifacts;

/// <summary>One language's narration, step by step.</summary>
internal sealed record VoiceLanguage(
    string Voice,
    IReadOnlyList<VoiceStepEntry> Steps);

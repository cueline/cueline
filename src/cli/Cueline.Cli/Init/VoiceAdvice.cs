namespace Cueline.Cli;

/// <summary>The default voice for a language, what else could be suggested, and why.</summary>
internal sealed record VoiceAdvice(
    string Language,
    string Engine,
    string Voice,
    string? Suggestion,
    string Reason,
    string? Caution,
    IReadOnlyList<VoiceOption> Options);

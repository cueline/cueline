namespace Cueline.Artifacts;

/// <summary>One voice that reads in a narration, and the engine that speaks it.</summary>
internal sealed record VoiceNarrator(string Engine, string Voice);

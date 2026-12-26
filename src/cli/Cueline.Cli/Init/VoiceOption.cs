namespace Cueline.Cli;

/// <summary>An engine, whether it can be used here now, and why or why not.</summary>
internal sealed record VoiceOption(string Engine, bool Available, string Why);

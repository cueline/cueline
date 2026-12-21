namespace Cueline.Cli.Mcp;

/// <summary>What connect_voice saved — by name only, never the value — and what the check said.</summary>
internal sealed record VoiceConnected(string Engine, IReadOnlyList<string> Saved, string Store, string Result, CommandOutput? Check);

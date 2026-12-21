namespace Cueline.Cli.Sandbox;

/// <summary>What the bootstrap script says when it has finished: <c>result.json</c>.</summary>
/// <param name="ExitCode">0 when every play went through.</param>
/// <param name="Message">One sentence about how it went.</param>
/// <param name="Screen">The Sandbox desktop's free area, when it could be measured.</param>
/// <param name="Plays">How each play ended, in order.</param>
internal sealed record SandboxResult(int ExitCode, string? Message, SandboxScreen? Screen, IReadOnlyList<SandboxPlayResult>? Plays);

namespace Cueline.Cli.Sandbox;

/// <summary>What a program printed, and how it ended.</summary>
/// <param name="ExitCode">Its exit code.</param>
/// <param name="Output">Standard output and standard error, one after the other.</param>
internal sealed record ProcessOutcome(int ExitCode, string Output);

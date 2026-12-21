namespace Cueline.Cli.Mcp;

/// <summary>What a command printed.</summary>
/// <param name="ExitCode">Its exit code.</param>
/// <param name="TimedOut">Whether it was stopped for running too long.</param>
/// <param name="Output">What it printed.</param>
internal sealed record CommandOutput(int ExitCode, bool TimedOut, string Output);

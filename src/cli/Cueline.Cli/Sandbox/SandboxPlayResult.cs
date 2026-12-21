namespace Cueline.Cli.Sandbox;

/// <summary>How one play inside the Sandbox ended.</summary>
/// <param name="Kind">Measure, record or frames, as the script wrote it.</param>
/// <param name="Language">The language, or <c>null</c>.</param>
/// <param name="ExitCode">The test run's exit code.</param>
internal sealed record SandboxPlayResult(string Kind, string? Language, int ExitCode);

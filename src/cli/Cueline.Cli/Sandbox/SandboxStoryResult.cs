namespace Cueline.Cli.Sandbox;

/// <summary>How one story of a queue ended inside the Sandbox: <c>stories/&lt;slug&gt;.json</c>.</summary>
/// <param name="Slug">The story.</param>
/// <param name="ExitCode">0 when every play of it went through; the failing play's exit code otherwise.</param>
/// <param name="Message">One sentence about how it went.</param>
/// <param name="Skipped">Whether it was not played at all: a STOP, or an earlier failure with <c>--stop-on-error</c>.</param>
internal sealed record SandboxStoryResult(string Slug, int ExitCode, string? Message, bool Skipped);

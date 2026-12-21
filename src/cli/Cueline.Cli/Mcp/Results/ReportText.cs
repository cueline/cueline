namespace Cueline.Cli.Mcp;

/// <summary>What the last render said.</summary>
/// <param name="Slug">The story.</param>
/// <param name="Path">Where the log is, or <c>null</c>.</param>
/// <param name="Report">What it printed.</param>
/// <param name="Failures">Where it stopped, per run.</param>
internal sealed record ReportText(string Slug, string? Path, string Report, IReadOnlyList<RenderFailure> Failures);

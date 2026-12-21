namespace Cueline.Cli.Mcp;

/// <summary>A guide a render left.</summary>
/// <param name="Language">Its language.</param>
/// <param name="Path">Where guide.md is.</param>
/// <param name="WrittenByThisRun">Whether this render wrote it, rather than an earlier one.</param>
internal sealed record GuideWritten(string Language, string Path, bool WrittenByThisRun);

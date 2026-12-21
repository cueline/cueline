namespace Cueline.Cli.Mcp;

/// <summary>A guide's text.</summary>
/// <param name="Path">Where guide.md is.</param>
/// <param name="Language">Its language.</param>
/// <param name="Markdown">What it says.</param>
/// <param name="Pictures">The step pictures beside it.</param>
/// <param name="WrittenAt">When it was written, UTC.</param>
internal sealed record GuideText(string Path, string Language, string Markdown, IReadOnlyList<string> Pictures, DateTime WrittenAt);

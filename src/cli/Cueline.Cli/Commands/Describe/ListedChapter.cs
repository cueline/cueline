namespace Cueline.Cli.Commands;

/// <summary>A step that opens a chapter.</summary>
/// <param name="Step">The step's number.</param>
/// <param name="Titles">The chapter's title in each language that has one.</param>
internal sealed record ListedChapter(int Step, IReadOnlyDictionary<string, string> Titles);

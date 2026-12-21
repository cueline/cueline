using Cueline.Cli.Commands;

namespace Cueline.Cli.Mcp;

/// <summary>One story, with the files that declare it.</summary>
/// <param name="Slug">What it publishes as.</param>
/// <param name="Type">Its class, with the namespace, or <c>null</c> for a story that is no .NET class.</param>
/// <param name="Titles">Its title per language.</param>
/// <param name="Languages">The languages it speaks.</param>
/// <param name="PerLanguage">Whether it is filmed once per language.</param>
/// <param name="Steps">How many numbered steps it has.</param>
/// <param name="Chapters">Where its chapters begin.</param>
/// <param name="Source">The files that declare its class.</param>
internal sealed record StoryEntry(
    string Slug,
    string? Type,
    IReadOnlyDictionary<string, string> Titles,
    IReadOnlyList<string> Languages,
    bool PerLanguage,
    int Steps,
    IReadOnlyList<ListedChapter> Chapters,
    IReadOnlyList<string> Source);

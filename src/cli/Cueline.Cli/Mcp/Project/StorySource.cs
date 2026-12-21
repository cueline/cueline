namespace Cueline.Cli.Mcp;

/// <summary>A story's source and the page objects it uses.</summary>
/// <param name="Slug">The story.</param>
/// <param name="Type">Its class.</param>
/// <param name="Files">The files declaring it.</param>
/// <param name="PageObjects">The page objects named in them.</param>
internal sealed record StorySource(string Slug, string? Type, IReadOnlyList<ProjectFile> Files, IReadOnlyList<ProjectFile> PageObjects);

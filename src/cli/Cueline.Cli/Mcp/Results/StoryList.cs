namespace Cueline.Cli.Mcp;

/// <summary>The stories of the project.</summary>
/// <param name="Assembly">The assembly they were read from, or <c>null</c> when the tests listed them (<c>"test.command"</c>).</param>
/// <param name="Stories">The stories.</param>
internal sealed record StoryList(string? Assembly, IReadOnlyList<StoryEntry> Stories);

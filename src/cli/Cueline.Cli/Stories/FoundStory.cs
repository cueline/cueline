namespace Cueline.Cli;

/// <summary>A story, and the class it was read from — which is what a test filter needs.</summary>
internal sealed record FoundStory(Type Type, Story Story);

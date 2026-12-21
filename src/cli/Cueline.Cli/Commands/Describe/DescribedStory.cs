using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>A story to describe: what it says, read from its code or written by its tests.</summary>
/// <param name="Steps">The story, as <c>steps.json</c> carries it.</param>
/// <param name="Class">The class it is read from, without its namespace, or <c>null</c> for a story not in .NET.</param>
/// <param name="Type">The class with its namespace, or <c>null</c> for a story not in .NET.</param>
internal sealed record DescribedStory(StepsDocument Steps, string? Class, string? Type);

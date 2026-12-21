using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>One part of a release's film: a whole story, or the chapter one step of it opens.</summary>
/// <param name="Story">The story, as <c>steps.json</c> carries it — read from an assembly or written by the tests.</param>
/// <param name="Step">The step that opens the new chapter, or <c>null</c> for the whole story.</param>
internal sealed record ReleasePart(StepsDocument Story, ReleaseStep? Step);

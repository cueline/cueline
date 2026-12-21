namespace Cueline.Artifacts;

/// <summary>A span to remove from the film, pulling everything after it back by the same amount.</summary>
internal sealed record TimelineCutEntry(int FromMs, int ToMs);

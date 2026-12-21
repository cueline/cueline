namespace Cueline.Render.Speech;

/// <summary>A clip that already exists, and how long it lasts.</summary>
internal sealed record CachedClip(string Path, int Ms);

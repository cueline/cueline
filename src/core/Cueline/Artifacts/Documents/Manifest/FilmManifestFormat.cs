namespace Cueline.Artifacts;

/// <summary>A version for feeds made from the film.</summary>
/// <param name="Name"><c>vertical</c> or <c>square</c>.</param>
/// <param name="File">The file.</param>
internal sealed record FilmManifestFormat(string Name, string File);

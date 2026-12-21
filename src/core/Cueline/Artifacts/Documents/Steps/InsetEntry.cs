namespace Cueline.Artifacts;

/// <summary>
/// A step's inset, as the story asked for it. Where it goes and how large it is are absent when the
/// story left them to the project's <c>look.inset</c>.
/// </summary>
/// <param name="Source"><c>"image"</c>, <c>"video"</c> or <c>"capture"</c>.</param>
/// <param name="File">The file, as the story named it, for a picture or a video; absent for a capture.</param>
/// <param name="Position">
/// <c>"top-right"</c>, <c>"top-left"</c>, <c>"bottom-right"</c>, <c>"bottom-left"</c>, <c>"left"</c> or
/// <c>"right"</c>, or absent for the project's default.
/// </param>
/// <param name="Size">How wide, as a share of the film's width, or absent for the project's default.</param>
/// <param name="Caption">A line under the picture, or absent for none.</param>
internal sealed record InsetEntry(
    string Source,
    string? File = null,
    string? Position = null,
    double? Size = null,
    string? Caption = null);

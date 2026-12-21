namespace Cueline.Render;

/// <summary>
/// One inset, ready to be laid on the film: when, what file, where, how large, and what to draw on it.
/// Made from a <see cref="PlacedInset"/> by <see cref="For"/>, once its files are found.
/// </summary>
/// <param name="N">Which step it belongs to.</param>
/// <param name="AtMs">When it begins to show, in the finished film — the card at the head included.</param>
/// <param name="Ms">How long it shows.</param>
/// <param name="File">The picture or video, as a path that can be opened from here.</param>
/// <param name="Video">Whether it is a video, looped for as long as it shows.</param>
/// <param name="Position">Where it goes: <c>top-right</c>, <c>top-left</c>, <c>bottom-right</c>, <c>bottom-left</c>, <c>left</c> or <c>right</c>.</param>
/// <param name="Size">How wide, as a share of the film's width.</param>
/// <param name="Highlight">A box to draw on the picture, in its own pixels, or <c>null</c>.</param>
/// <param name="PictureWidth">How wide the picture is, when known — needed for <paramref name="Highlight"/>.</param>
/// <param name="PictureHeight">How tall.</param>
/// <param name="Caption">A picture of the caption, photographed at the inset's width, or <c>null</c>.</param>
/// <param name="Density">How many of the picture's pixels make one pixel of the page it was taken from; it is never shown larger than that.</param>
internal sealed record InsetLayer(
    int N,
    int AtMs,
    int Ms,
    string File,
    bool Video,
    string Position,
    double Size,
    PixelRect? Highlight = null,
    int? PictureWidth = null,
    int? PictureHeight = null,
    string? Caption = null,
    double Density = 1)
{
    /// <summary>
    /// An inset from the plan, with the project's defaults filled in where the story said nothing.
    /// </summary>
    /// <param name="placed">The inset, as the plan placed it.</param>
    /// <param name="look">The project's defaults.</param>
    /// <param name="file">Its picture or video, found.</param>
    /// <param name="caption">Its caption, photographed, or <c>null</c>.</param>
    public static InsetLayer For(PlacedInset placed, InsetLook look, string file, string? caption = null)
    {
        ArgumentNullException.ThrowIfNull(placed);
        ArgumentNullException.ThrowIfNull(look);

        var position = placed.Inset.Position ?? look.Position;

        // Checked here, where a misspelling still has a name to it, rather than in the graph.
        InsetPlaces.Parse(position);

        return new InsetLayer(
            placed.N,
            placed.AtMs,
            placed.Ms,
            file,
            placed.Inset.Source == "video",
            position,
            placed.Inset.Size ?? look.Size,
            placed.Captured?.Highlight is { } box ? new PixelRect(box.X, box.Y, box.W, box.H) : null,
            placed.Captured?.Width,
            placed.Captured?.Height,
            caption,
            placed.Captured?.Density is double density && density > 0 ? density : 1);
    }
}

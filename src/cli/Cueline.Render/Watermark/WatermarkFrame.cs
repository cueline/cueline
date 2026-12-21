namespace Cueline.Render;

/// <summary>
/// A watermark of a size, in a film of a size, at a margin from the edges: where each of the nine places
/// puts it, and whether it covers any of a step's boxes there.
/// </summary>
/// <param name="MarginPx">How far from the edges it sits.</param>
/// <param name="MarkWidth">How wide the mark is.</param>
/// <param name="MarkHeight">How tall the mark is.</param>
/// <param name="FilmWidth">How wide the film is.</param>
/// <param name="FilmHeight">How tall the film is.</param>
internal readonly record struct WatermarkFrame(int MarginPx, int MarkWidth, int MarkHeight, int FilmWidth, int FilmHeight)
{
    /// <summary>Whether the mark in <paramref name="column"/> and <paramref name="row"/> covers any of the boxes.</summary>
    /// <param name="boxes">The boxes, as shares of the film's width and height.</param>
    /// <param name="column">The column, as <see cref="WatermarkPositions"/> numbers them.</param>
    /// <param name="row">The row, as <see cref="WatermarkPositions"/> numbers them.</param>
    public bool Covers(IReadOnlyList<ControlBox> boxes, int column, int row)
    {
        var x = Along(column, FilmWidth, MarkWidth);
        var y = Along(row, FilmHeight, MarkHeight);
        // Copied out: a lambda in a struct cannot read its fields.
        var (filmWidth, filmHeight, markWidth, markHeight) = (FilmWidth, FilmHeight, MarkWidth, MarkHeight);

        return boxes.Any(b =>
            b.X * filmWidth < x + markWidth && (b.X + b.Width) * filmWidth > x &&
            b.Y * filmHeight < y + markHeight && (b.Y + b.Height) * filmHeight > y);
    }

    /// <summary>Where the mark starts along one side: at the margin, in the middle, or at the far margin.</summary>
    private int Along(int place, int film, int mark) => place switch
    {
        WatermarkPositions.Start => MarginPx,
        WatermarkPositions.Middle => (film - mark) / 2,
        _ => film - mark - MarginPx,
    };
}

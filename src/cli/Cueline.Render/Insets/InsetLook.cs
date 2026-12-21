using System.Globalization;

using Cueline.Artifacts;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// How every inset in a film looks, from the project's <c>look.inset</c>. A step says where its own
/// inset goes and how large it is; this says everything else, and the default for those two.
/// </summary>
internal sealed record InsetLook
{
    /// <summary>Where an inset goes when its step does not say: <c>top-right</c> and the rest.</summary>
    public string Position { get; init; } = "top-right";

    /// <summary>How wide an inset is when its step does not say, as a share of the film's width.</summary>
    public double Size { get; init; } = 0.3;

    /// <summary>How far from the edges of the film, in pixels.</summary>
    public int MarginPx { get; init; } = 32;

    /// <summary>The colour of the frame round the picture and of a caption's card, <c>#rrggbb</c>.</summary>
    public string Border { get; init; } = "#ffffff";

    /// <summary>How thick the frame is, in pixels of the film; 0 for none.</summary>
    public int BorderPx { get; init; } = 4;

    /// <summary>Whether a soft shadow falls behind it.</summary>
    public bool Shadow { get; init; } = true;

    /// <summary>How long it takes to fade in and to fade out, in milliseconds; 0 to cut straight in.</summary>
    public int FadeMs { get; init; } = 250;

    /// <summary>The colour of the box drawn round the element a captured picture points at, <c>#rrggbb</c>.</summary>
    public string HighlightColor { get; init; } = "#f43f5e";

    /// <summary>How thick that box is, in pixels of the film.</summary>
    public int HighlightPx { get; init; } = 4;

    /// <summary>A thin line round the outside of the frame, <c>#rrggbb</c>, so a white frame shows on a white page.</summary>
    public string Outline { get; init; } = "#d0d7de";

    /// <summary>How thick that line is, in pixels of the film; 0 for none.</summary>
    public int OutlinePx { get; init; } = 1;

    /// <summary>How much a captured picture is darkened round its boxed element, 0 to 1.</summary>
    public double Dim { get; init; } = 0.2;

    /// <summary>How far the shadow spreads round the frame, in pixels of a film this tall; 0 without one.</summary>
    public int ShadowFor(int filmHeight) => Shadow ? Math.Max(6, (filmHeight / 90) & ~1) : 0;

    /// <summary>
    /// The largest the picture inside an inset may be, in pixels of the film — the one measure the
    /// cut and the caption are both made to, so the two meet edge to edge.
    /// <para>
    /// Its share of the film's width, less the frame round it; and no taller than leaves the film
    /// visible — a little over half of it in a corner, all but the margins in a side panel — less the
    /// frame and the caption under it. The shadow lives in the margin; a margin narrower than the
    /// shadow is widened to it, so nothing is pushed off the film.
    /// </para>
    /// </summary>
    /// <param name="filmWidth">How wide the film is.</param>
    /// <param name="filmHeight">How tall.</param>
    /// <param name="size">The inset's share of the film's width.</param>
    /// <param name="position">Where it goes.</param>
    /// <param name="captionWidth">How wide its caption's picture is, or 0 for no caption.</param>
    /// <param name="captionHeight">How tall.</param>
    public (int Width, int Height) ContentBox(
        int filmWidth, int filmHeight, double size, string position, int captionWidth = 0, int captionHeight = 0)
    {
        var frame = BorderPx + OutlinePx;
        var edge = Math.Max(MarginPx, ShadowFor(filmHeight));
        var width = Even(Math.Min((int)Math.Round(filmWidth * size), filmWidth - (2 * edge)) - (2 * frame));

        var available = InsetPlaces.IsSide(position)
            ? filmHeight - (2 * edge)
            : (int)Math.Round(filmHeight * CornerHeightShare);

        var caption = captionWidth > 0 ? (int)Math.Ceiling(captionHeight * width / (double)captionWidth) : 0;

        return (width, Even(available - (2 * frame) - caption));
    }

    /// <summary>How much of the film's height an inset in a corner may take, frame and caption included.</summary>
    private const double CornerHeightShare = 0.55;

    /// <summary>The smallest share of the film's width an inset can take — the same bound a step is held to.</summary>
    public const double MinSize = 0.05;

    /// <summary>The largest.</summary>
    public const double MaxSize = 0.9;

    /// <summary>
    /// The project's <c>look.inset</c>, checked: a position that is not one, or a colour ffmpeg would
    /// refuse, stops the cut before anything is encoded, with the setting named.
    /// </summary>
    public static InsetLook From(InsetLookEntry entry) => From(entry, null);

    /// <summary>
    /// The project's <c>look.inset</c>, checked, with the colours it leaves out taken from the brand's
    /// declared roles: the frame from the surface, its outline from the muted colour, the box round
    /// the element from the accent (see <see cref="BrandMarks"/>). A colour written in <c>look.inset</c>
    /// wins; a project without <c>"brand"</c> gets the insets it always had.
    /// </summary>
    /// <param name="entry">The project's <c>look.inset</c>.</param>
    /// <param name="brand">The project's <c>brand</c>, or <c>null</c>.</param>
    public static InsetLook From(InsetLookEntry entry, BrandEntry? brand)
    {
        ArgumentNullException.ThrowIfNull(entry);

        entry = WithBrand(entry, brand);

        var position = Checked(entry);

        return new InsetLook
        {
            Position = position,
            Size = entry.Size,
            MarginPx = entry.MarginPx,
            Border = "#" + InsetPlaces.Hex(entry.Border),
            BorderPx = entry.BorderPx,
            Shadow = entry.Shadow,
            FadeMs = entry.FadeMs,
            HighlightColor = "#" + InsetPlaces.Hex(entry.HighlightColor),
            HighlightPx = entry.HighlightPx,
            Outline = "#" + InsetPlaces.Hex(entry.Outline),
            OutlinePx = entry.OutlinePx,
            Dim = entry.Dim,
        };
    }

    /// <summary>The entry with every colour it does not write taken from the brand's roles.</summary>
    private static InsetLookEntry WithBrand(InsetLookEntry entry, BrandEntry? brand) => entry with
    {
        Border = entry.BorderGiven ? entry.Border : BrandMarks.Frame(brand) ?? entry.Border,
        Outline = entry.OutlineGiven ? entry.Outline : BrandMarks.FrameOutline(brand) ?? entry.Outline,
        HighlightColor = entry.HighlightColorGiven ? entry.HighlightColor : BrandMarks.Highlight(brand) ?? entry.HighlightColor,
    };

    /// <summary>Checks every setting of the entry, and hands back its position, as the filters name it.</summary>
    /// <exception cref="RenderException">A setting is out of its range.</exception>
    private static string Checked(InsetLookEntry entry)
    {
        var position = entry.Position?.Trim().ToLowerInvariant() ?? string.Empty;

        if (!InsetPlaces.Names.Contains(position))
            throw new RenderException(
                $"\"look.inset.position\" is \"{entry.Position}\" in cueline.json; it can be " +
                $"{string.Join(", ", InsetPlaces.Names.Select(n => $"\"{n}\""))}.");

        if (double.IsNaN(entry.Size) || entry.Size < MinSize || entry.Size > MaxSize)
            throw new RenderException(
                $"\"look.inset.size\" is {entry.Size.ToString(CultureInfo.InvariantCulture)} in cueline.json; " +
                $"it is a share of the film's width, between {MinSize.ToString(CultureInfo.InvariantCulture)} " +
                $"and {MaxSize.ToString(CultureInfo.InvariantCulture)}.");

        if (AnyNegative(entry.MarginPx, entry.BorderPx, entry.FadeMs, entry.HighlightPx, entry.OutlinePx))
            throw new RenderException(
                "\"look.inset\" has a negative margin, border, outline, fade or highlight in cueline.json. " +
                "Each is a number of pixels or milliseconds, 0 at the least.");

        if (double.IsNaN(entry.Dim) || entry.Dim < 0 || entry.Dim > 1)
            throw new RenderException(
                $"\"look.inset.dim\" is {entry.Dim.ToString(CultureInfo.InvariantCulture)} in cueline.json; " +
                "it is how much the picture is darkened round the boxed element, from 0 to 1.");

        return position;
    }

    private static bool AnyNegative(params ReadOnlySpan<int> values)
    {
        foreach (var value in values)
        {
            if (value < 0)
                return true;
        }

        return false;
    }
}

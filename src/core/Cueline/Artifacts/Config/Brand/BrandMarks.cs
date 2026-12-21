namespace Cueline.Artifacts;

/// <summary>
/// The colours the marks drawn on a recording take from <c>"brand"</c>: the ring a click leaves, the
/// box round what a picture points at, an inset's frame, the block that covers data.
/// <para>
/// Only from roles the project declares. Cueline's own marks were never in its cards' colours — the
/// ring is red, the cover near black, the frame white — and one accent cannot be two of today's reds,
/// so a project without <c>"brand"</c> keeps every mark as it was. A colour written in <c>"look"</c>
/// always wins over the brand's.
/// </para>
/// </summary>
internal static class BrandMarks
{
    /// <summary>The ring a click leaves: the accent, or <c>null</c> when none is declared.</summary>
    public static string? Click(BrandEntry? brand) => BrandStyle.Color(brand?.Colors.Accent, "accent");

    /// <summary>The box round the element an inset's picture points at: the accent.</summary>
    public static string? Highlight(BrandEntry? brand) => BrandStyle.Color(brand?.Colors.Accent, "accent");

    /// <summary>An inset's frame and its caption's card: the surface.</summary>
    public static string? Frame(BrandEntry? brand) => BrandStyle.Color(brand?.Colors.Surface, "surface");

    /// <summary>The thin line round an inset's frame: the muted colour.</summary>
    public static string? FrameOutline(BrandEntry? brand) => BrandStyle.Color(brand?.Colors.Muted, "muted");

    /// <summary>
    /// The block that covers data: the darker of the declared background and text, so a cover still
    /// reads as a cover — dark — whichever way round the brand is.
    /// </summary>
    public static string? Cover(BrandEntry? brand)
    {
        var candidates = new[]
        {
            BrandStyle.Color(brand?.Colors.Background, "background"),
            BrandStyle.Color(brand?.Colors.Text, "text"),
        };

        return candidates.OfType<string>().MinBy(HexColor.Luminance);
    }
}

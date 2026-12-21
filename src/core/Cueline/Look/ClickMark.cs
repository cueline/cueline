using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// The ring a click leaves: where the pointer pressed, widening and fading.
/// <para>
/// Drawn by whatever plays the story — into the page in a browser, as a window of its own on a
/// desktop — so it is in the recording, not added by the renderer: it has to be exactly where the
/// pointer was, at exactly the moment it pressed.
/// </para>
/// </summary>
/// <param name="R">Red.</param>
/// <param name="G">Green.</param>
/// <param name="B">Blue.</param>
/// <param name="Size">How wide the ring grows, in pixels of the screen being recorded.</param>
public sealed record ClickMark(byte R, byte G, byte B, int Size)
{
    /// <summary>The smallest ring worth drawing and the largest that is still a mark rather than a flash.</summary>
    public const int MinSize = 12, MaxSize = 400;

    /// <summary>The ring a browser run draws by default: red, 44 pixels.</summary>
    public static ClickMark Default { get; } = new(0xFF, 0x3B, 0x30, 44);

    /// <summary>No mark at all.</summary>
    public static ClickMark None { get; } = new(0, 0, 0, 0);

    /// <summary>Whether this mark draws anything.</summary>
    public bool Shown => Size > 0;

    /// <summary>The colour as CSS writes it.</summary>
    public string Css => HexColor.Css(R, G, B);

    /// <summary>
    /// The mark a project asked for in <c>"look": { "click": ... }</c>, in the brand's accent when it names
    /// no colour of its own (see <see cref="BrandMarks.Click"/>) — or <c>null</c> when it asked for nothing,
    /// so each kind of run keeps its own default.
    /// </summary>
    /// <param name="entry">The project's <c>look.click</c>, or <c>null</c>.</param>
    /// <param name="brand">The project's <c>brand</c>, or <c>null</c>.</param>
    /// <exception cref="CuelineException">An unknown mark, a colour that is not one, or a size out of range.</exception>
    internal static ClickMark? From(ClickEntry? entry, BrandEntry? brand = null)
    {
        if (entry is null)
            return null;

        switch (entry.Mark?.Trim().ToLowerInvariant())
        {
            case "none":
                return None;
            case null or "" or "ripple":
                break;
            default:
                throw new CuelineException(
                    $"cueline.json: \"look.click.mark\" is \"{entry.Mark}\"; it can be \"ripple\" or \"none\".");
        }

        var color = entry.Color ?? BrandMarks.Click(brand);
        var (r, g, b) = color is null ? (Default.R, Default.G, Default.B) : HexColor.Required(color, "look.click.color");
        var size = entry.Size ?? Default.Size;

        if (size is < MinSize or > MaxSize)
        {
            throw new CuelineException(
                $"cueline.json: \"look.click.size\" is {size}; it has to be between {MinSize} and {MaxSize} pixels.");
        }

        return new ClickMark(r, g, b, size);
    }

    /// <summary>
    /// The ring a browser run draws when the project says nothing in <c>"look.click"</c>: the red one in
    /// the brand's accent, or <c>null</c> — the red one itself — when the brand declares no accent.
    /// </summary>
    /// <param name="brand">The project's <c>brand</c>, or <c>null</c>.</param>
    internal static ClickMark? Branded(BrandEntry? brand)
    {
        if (BrandMarks.Click(brand) is not { } accent)
            return null;

        var (r, g, b) = HexColor.Required(accent, "look.click.color");

        return Default with { R = r, G = g, B = b };
    }

    /// <summary>
    /// The ring a browser run draws: the project's <c>look.click</c>, or else the default ring in the
    /// brand's accent (<see cref="Branded"/>), or <c>null</c> for the plain default. A desktop run uses
    /// <see cref="From"/> alone: it draws no ring unless asked.
    /// </summary>
    internal static ClickMark? ForBrowser(ClickEntry? entry, BrandEntry? brand) => From(entry, brand) ?? Branded(brand);
}

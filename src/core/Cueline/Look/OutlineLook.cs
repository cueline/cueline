using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// The frame the <see cref="Highlight.Outline"/> style draws round the target of a step: its colour,
/// how thick it is, how long it holds and how long it takes to fade.
/// <para>
/// Drawn by whatever plays the story — into the page in a browser, as a window of its own on a
/// desktop — so it is in the recording. <see cref="Default"/> is the default frame,
/// which a project that says nothing in <c>"look.outline"</c> films.
/// </para>
/// </summary>
/// <param name="R">Red.</param>
/// <param name="G">Green.</param>
/// <param name="B">Blue.</param>
/// <param name="WidthPx">How thick the frame is, in CSS pixels (screen pixels on a desktop).</param>
/// <param name="Hold">How long the frame stays up before it starts to fade.</param>
/// <param name="Fade">How long the frame takes to fade out.</param>
public sealed record OutlineLook(byte R, byte G, byte B, int WidthPx, TimeSpan Hold, TimeSpan Fade)
{
    /// <summary>The thickest frame that is still a frame rather than a block.</summary>
    public const int MaxWidthPx = 40;

    /// <summary>The longest a frame may hold or fade: a minute is already far past any step.</summary>
    internal const int MaxMs = 60_000;

    /// <summary>The default frame: red, 3 pixels, held 1100 ms, faded over 380 ms.</summary>
    public static OutlineLook Default { get; } = new(0xFF, 0x3B, 0x30, 3, TimeSpan.FromMilliseconds(1100), TimeSpan.FromMilliseconds(380));

    /// <summary><see cref="Hold"/> in whole milliseconds.</summary>
    internal int HoldMs => (int)Hold.TotalMilliseconds;

    /// <summary><see cref="Fade"/> in whole milliseconds.</summary>
    internal int FadeMs => (int)Fade.TotalMilliseconds;

    /// <summary>The colour as CSS writes it.</summary>
    public string Css => HexColor.Css(R, G, B);

    /// <summary>The frame as the page script (<c>look.js</c>) reads it: the third argument of <c>light</c>.</summary>
    internal IReadOnlyDictionary<string, object> Script => new Dictionary<string, object>
    {
        ["color"] = Css,
        ["widthPx"] = WidthPx,
        ["holdMs"] = HoldMs,
        ["fadeMs"] = FadeMs,
    };

    /// <summary>
    /// The frame a project asked for in <c>"look": { "outline": ... }</c>, each field it leaves out taken
    /// from <see cref="Default"/> — except the colour, which falls back to the brand's accent when the
    /// project declares one (as the ring a click leaves does, see <see cref="ClickMark.Branded"/>), and
    /// to red when it does not.
    /// </summary>
    /// <param name="entry">The project's <c>look.outline</c>, or <c>null</c>.</param>
    /// <param name="brand">The project's <c>brand</c>, or <c>null</c>.</param>
    /// <exception cref="CuelineException">A colour that is not one, or a number out of range.</exception>
    internal static OutlineLook From(OutlineEntry? entry, BrandEntry? brand = null)
    {
        var color = entry?.Color ?? BrandMarks.Highlight(brand);
        var (r, g, b) = color is null ? (Default.R, Default.G, Default.B) : HexColor.Required(color, "look.outline.color");

        return new OutlineLook(
            r,
            g,
            b,
            Checked("widthPx", entry?.WidthPx ?? Default.WidthPx, 1, MaxWidthPx),
            TimeSpan.FromMilliseconds(Checked("holdMs", entry?.HoldMs ?? Default.HoldMs, 0, MaxMs)),
            TimeSpan.FromMilliseconds(Checked("fadeMs", entry?.FadeMs ?? Default.FadeMs, 0, MaxMs)));
    }

    private static int Checked(string key, int value, int min, int max)
    {
        if (value < min || value > max)
        {
            throw new CuelineException(
                $"cueline.json: \"look.outline.{key}\" is {value}; it has to be between {min} and {max}.");
        }

        return value;
    }
}

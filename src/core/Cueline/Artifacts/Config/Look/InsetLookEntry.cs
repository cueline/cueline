using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>
/// How insets look: <c>"look": { "inset": { "position": "top-right", "size": 0.3, ... } }</c>.
/// <para>
/// A step says where its own inset goes and how large it is; everything else is the project's, so
/// one line here restyles every inset in every film.
/// </para>
/// </summary>
internal sealed record InsetLookEntry
{
    /// <summary>
    /// Where an inset goes when its step does not say: <c>top-right</c> (the default), <c>top-left</c>,
    /// <c>bottom-right</c>, <c>bottom-left</c>, or <c>left</c> / <c>right</c> for a panel down that side.
    /// </summary>
    public string Position { get; init; } = "top-right";

    /// <summary>How wide an inset is when its step does not say, as a share of the film's width.</summary>
    public double Size { get; init; } = 0.3;

    /// <summary>How far from the edges of the film, in pixels.</summary>
    public int MarginPx { get; init; } = 32;

    /// <summary>
    /// The colour of the frame round the picture and of a caption's card, <c>#rrggbb</c>. Left out, the
    /// brand's declared surface, else white.
    /// </summary>
    public string Border
    {
        get => _border;
        init
        {
            _border = value;
            BorderGiven = true;
        }
    }

    /// <summary>Whether <see cref="Border"/> was written, rather than left to the brand or the default.</summary>
    [JsonIgnore]
    public bool BorderGiven { get; private init; }

    private readonly string _border = "#ffffff";

    /// <summary>How thick that frame is, in pixels; 0 for none.</summary>
    public int BorderPx { get; init; } = 4;

    /// <summary>Whether a soft shadow falls behind the picture.</summary>
    public bool Shadow { get; init; } = true;

    /// <summary>How long it fades in and out, in milliseconds; 0 to cut straight in.</summary>
    public int FadeMs { get; init; } = 250;

    /// <summary>
    /// The colour of the box drawn round the element a picture taken during the run points at. Left
    /// out, the brand's declared accent, else <c>#f43f5e</c>.
    /// </summary>
    public string HighlightColor
    {
        get => _highlightColor;
        init
        {
            _highlightColor = value;
            HighlightColorGiven = true;
        }
    }

    /// <summary>Whether <see cref="HighlightColor"/> was written, rather than left to the brand or the default.</summary>
    [JsonIgnore]
    public bool HighlightColorGiven { get; private init; }

    private readonly string _highlightColor = "#f43f5e";

    /// <summary>How thick that box is, in pixels of the film.</summary>
    public int HighlightPx { get; init; } = 4;

    /// <summary>
    /// A thin line round the outside of the frame, <c>#rrggbb</c> — what keeps a white frame visible
    /// on a white page. Left out, the brand's declared muted colour, else <c>#d0d7de</c>.
    /// </summary>
    public string Outline
    {
        get => _outline;
        init
        {
            _outline = value;
            OutlineGiven = true;
        }
    }

    /// <summary>Whether <see cref="Outline"/> was written, rather than left to the brand or the default.</summary>
    [JsonIgnore]
    public bool OutlineGiven { get; private init; }

    private readonly string _outline = "#d0d7de";

    /// <summary>How thick that line is, in pixels; 0 for none.</summary>
    public int OutlinePx { get; init; } = 1;

    /// <summary>
    /// How much a picture taken during the run is darkened round the boxed element, from 0 (not at
    /// all) to 1 (black) — so what sits next to the element does not compete with it.
    /// </summary>
    public double Dim { get; init; } = 0.2;
}

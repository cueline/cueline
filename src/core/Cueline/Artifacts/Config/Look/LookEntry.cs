using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>
/// What the finished film carries that the application never drew.
/// <para>
/// Everything here is off until a project asks for it. A mark in the corner and a card at the head
/// change how every film a project has ever made looks, and arriving with an upgrade is not how
/// that should happen.
/// </para>
/// </summary>
internal sealed record LookEntry
{
    /// <summary>A mark in the corner of every film, or <c>null</c> for none.</summary>
    public WatermarkEntry? Watermark { get; init; }

    /// <summary>A card at the head of every film, or <c>null</c> for none.</summary>
    public BumperEntry? Bumper { get; init; }

    /// <summary>
    /// How the target of each step is shown: <c>"dim"</c> (the default), <c>"outline"</c> or
    /// <c>"none"</c>. Read by the run, not by the renderer — it is drawn into the recording.
    /// </summary>
    public string? Highlight { get; init; }

    /// <summary>
    /// When the page travels to the target of a step: <c>"when-needed"</c> (the default) or
    /// <c>"center"</c>. Read by the run, like <see cref="Highlight"/>.
    /// </summary>
    public string? Scroll { get; init; }

    /// <summary>
    /// Where a step's action falls in its sentence: <c>"auto"</c> (the default — a click or typing
    /// lands as its sentence ends, anything else shows as its sentence starts), <c>"show-first"</c>
    /// or <c>"act-last"</c>. Read by the run, like <see cref="Highlight"/>.
    /// </summary>
    public string? Timing { get; init; }

    /// <summary>
    /// The mark left where the pointer clicks: a ring that widens and fades. <c>null</c> keeps each
    /// kind of run as it is — a red ring in a browser, nothing on a desktop. Read by the run, like
    /// <see cref="Highlight"/>.
    /// </summary>
    public ClickEntry? Click { get; init; }

    /// <summary>
    /// The frame the <c>"outline"</c> highlight draws round a step's target: its colour, width and how
    /// long it holds and fades. <c>null</c> keeps the default frame. Read by the run, like
    /// <see cref="Highlight"/>.
    /// </summary>
    public OutlineEntry? Outline { get; init; }

    /// <summary>
    /// The picture the film shows when it is not playing, or <c>null</c> to leave that to whatever
    /// shows the file. Read by the cut, once the film exists.
    /// </summary>
    public PosterEntry? Poster { get; init; }

    /// <summary>
    /// How the small pictures steps show in a corner look, and where they go when a step does not say.
    /// Read by the cut. Nothing shows an inset unless a step asks for one, so the defaults change no
    /// film that does not.
    /// </summary>
    public InsetLookEntry Inset { get; init; } = new();

    /// <summary>
    /// How the agenda slate looks — the "What we will see" a story asks for with <c>Step.Agenda()</c>.
    /// Read by the cut. Nothing shows an agenda unless a story asks for one, so the defaults change
    /// no film that does not.
    /// </summary>
    public AgendaLookEntry Agenda { get; init; } = new();

    /// <summary>A slate at the end of every film, or <c>null</c> for none. Read by the cut.</summary>
    public OutroEntry? Outro { get; init; }

    /// <summary>
    /// A track under the narration, ducked while the narrator speaks, or <c>null</c> for none. Read by
    /// the cut.
    /// </summary>
    public MusicEntry? Music { get; init; }

    /// <summary>
    /// What is covered in every film, and how covered data looks, or <c>null</c> to cover nothing a
    /// story does not ask for. Read by the run: covering happens where the picture is drawn.
    /// </summary>
    public RedactEntry? Redact { get; init; }

    /// <summary>
    /// What comes before the recording: a video of the project's own, then the title card. <c>null</c>
    /// leaves the card to <see cref="Bumper"/>, which describes the same card under another key. Read by the cut.
    /// <para>
    /// Left out, the card is <see cref="Bumper"/>'s; written as <c>null</c>, nothing opens the film —
    /// not even a card <see cref="Bumper"/> still describes: a variant switching the opening off means it.
    /// </para>
    /// </summary>
    public OpeningEntry? Opening
    {
        get => _opening;
        init
        {
            _opening = value;
            OpeningGiven = true;
        }
    }

    /// <summary>
    /// What comes after the recording: the end slate, then a video of the project's own. <c>null</c>
    /// leaves the slate to <see cref="Outro"/>, which describes the same slate under another key. Read by the cut.
    /// <para>
    /// Left out, the slate is <see cref="Outro"/>'s; written as <c>null</c>, nothing closes the film.
    /// </para>
    /// </summary>
    public ClosingEntry? Closing
    {
        get => _closing;
        init
        {
            _closing = value;
            ClosingGiven = true;
        }
    }

    /// <summary>Whether <see cref="Opening"/> was written at all — <c>null</c> included — rather than left out.</summary>
    [JsonIgnore]
    public bool OpeningGiven { get; private init; }

    /// <summary>Whether <see cref="Closing"/> was written at all — <c>null</c> included — rather than left out.</summary>
    [JsonIgnore]
    public bool ClosingGiven { get; private init; }

    /// <summary>
    /// The title card a film opens on: <c>opening.card</c>, or <c>bumper</c> when that is left out.
    /// <c>"opening": null</c> or <c>"opening": { "card": null }</c> is no card at all.
    /// </summary>
    [JsonIgnore]
    public BumperEntry? OpeningCard => Opening switch
    {
        null when OpeningGiven => null,
        { CardGiven: true } given => given.Card,
        _ => Bumper,
    };

    /// <summary>
    /// The slate a film ends on: <c>closing.card</c>, or <c>outro</c> when that is left out.
    /// <c>"closing": null</c> or <c>"closing": { "card": null }</c> is no slate at all.
    /// </summary>
    [JsonIgnore]
    public OutroEntry? ClosingCard => Closing switch
    {
        null when ClosingGiven => null,
        { CardGiven: true } given => given.Card,
        _ => Outro,
    };

    private readonly OpeningEntry? _opening;
    private readonly ClosingEntry? _closing;
}

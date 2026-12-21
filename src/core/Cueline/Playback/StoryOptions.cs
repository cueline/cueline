namespace Cueline;

/// <summary>
/// How a run is set up, whatever it plays on — the part every engine shares. Each setting left
/// <c>null</c> comes from the project's <c>cueline.json</c> when the run opens, so the number exists once.
/// </summary>
public abstract record StoryOptions
{
    /// <summary>
    /// The width of the picture, and therefore of the film — or <c>null</c> to take the project's
    /// <c>capture.width</c>. Recording captures the page or the window at this size, and the film is cut
    /// to it; stating it here overrides the project for one story.
    /// </summary>
    public int? Width { get; init; }

    /// <summary>The height of the picture, or <c>null</c> to take the project's <c>capture.height</c>. See <see cref="Width"/>.</summary>
    public int? Height { get; init; }

    /// <summary>
    /// Frames a second the recording is written at, or <c>null</c> to take the project's
    /// <c>encoding.fps</c> (30 if it says nothing). The film's own rate, so the cut has nothing to make
    /// up: a take recorded at 25 and cut to 30 repeats every sixth frame.
    /// </summary>
    public int? Fps { get; init; }

    /// <summary>How fast the run moves. Set by the run from what it is for; see <see cref="Cueline.Tempo"/>.</summary>
    public Tempo Tempo { get; init; } = Tempo.Human;

    /// <summary>
    /// How the target of each step is shown, or <c>null</c> to take the project's <c>look.highlight</c>
    /// (dim when it says nothing). See <see cref="Cueline.Highlight"/>.
    /// </summary>
    public Highlight? Highlight { get; init; }

    /// <summary>
    /// The ring a click leaves, or <c>null</c> to take the project's <c>look.click</c>. A browser draws
    /// the red ring when the project says nothing; a desktop draws none. See <see cref="Cueline.ClickMark"/>.
    /// </summary>
    public ClickMark? Click { get; init; }

    /// <summary>
    /// The frame the outline style draws round a step's target, or <c>null</c> to take the project's
    /// <c>look.outline</c> (the red frame if it says nothing). See <see cref="OutlineLook"/>.
    /// </summary>
    public OutlineLook? Outline { get; init; }

    /// <summary>
    /// How covered data looks and what is covered in every film from its first frame, or <c>null</c> to
    /// take the project's <c>look.redact</c> (nothing covered if it says nothing). See <see cref="Redaction"/>.
    /// </summary>
    public RedactLook? Redact { get; init; }

    /// <summary>
    /// Where recordings go, or <c>null</c> to record nothing — the right default: a story is run far more
    /// often as a plain test than as a film. Set by the run when the command line asks for a film.
    /// </summary>
    public string? VideoDirectory { get; init; }

    /// <summary>
    /// Where a frames-only run (<c>cueline render --frames-only</c>) writes the guide's pictures — into
    /// <c>stills/</c>, beside <c>stills.json</c> — or <c>null</c> for none. Set by the run; see
    /// <see cref="Recording.Frames"/>.
    /// </summary>
    public string? FramesFolder { get; init; }

    /// <summary>
    /// How long the clapperboard stays up at the head of each take: generous rather than tight, so it is
    /// still up when the recorder starts writing. It is cut from the film.
    /// </summary>
    public TimeSpan SlateHold { get; init; } = SlateCard.DefaultHold;

    /// <summary>The ffmpeg a recording is written with — a name on the PATH or a full path.</summary>
    public string Ffmpeg { get; init; } = FfmpegCommands.Ffmpeg;

    /// <summary>Whether a cursor is drawn for the viewer to follow: never on a run that is neither filmed nor photographed.</summary>
    internal bool ShowCursor => (VideoDirectory is not null || FramesFolder is not null) && Tempo.HasAudience;
}

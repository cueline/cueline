namespace Cueline.Render;

/// <summary>How the finished film is encoded.</summary>
internal sealed record CutOptions
{
    /// <summary>Width of the finished film.</summary>
    public int Width { get; init; } = 1920;

    /// <summary>Height of the finished film.</summary>
    public int Height { get; init; } = 1080;

    /// <summary>Frames per second. Steady, whatever the recording did.</summary>
    public int Fps { get; init; } = 30;

    /// <summary>
    /// What encodes the picture. Left as the software encoder on purpose: a hardware one is far
    /// faster but produces a different file on a different machine, which is exactly what nobody
    /// wants from a build.
    /// </summary>
    public string VideoCodec { get; init; } = DefaultVideoCodec;

    /// <summary>The encoder a film is written with unless the project names another.</summary>
    public const string DefaultVideoCodec = "libx264";

    /// <summary>How hard the encoder works, or <c>null</c> to say nothing about it.</summary>
    public string? Preset { get; init; } = "slow";

    /// <summary>
    /// Quality, lower being better, or <c>null</c> to say nothing about it. Ten keeps the browser's
    /// dithered dark gradients of boards and title cards as they were recorded; sixteen and eighteen
    /// smeared them into bands and blocks.
    /// </summary>
    public int? Crf { get; init; } = 10;

    /// <summary>Narration is one voice; mono at this rate is indistinguishable and half the size.</summary>
    public string AudioBitrate { get; init; } = "192k";

    /// <summary>
    /// Anything else to hand ffmpeg, verbatim, after everything else and before the output.
    /// <para>
    /// The escape hatch. No fixed set of settings survives contact with every encoder anyone might
    /// want, and a project pointed at a graphics card needs to say things this record has never
    /// heard of.
    /// </para>
    /// </summary>
    public IReadOnlyList<string> ExtraArgs { get; init; } = [];

    /// <summary>
    /// Where the chapter list and a long filter graph are written for ffmpeg to read —
    /// <c>.cueline/cache/tmp</c> in a project — or <c>null</c> for the system's temporary folder.
    /// </summary>
    public string? TemporaryDirectory { get; init; }

    /// <summary>A mark laid over every frame, or <c>null</c> for none.</summary>
    public WatermarkOptions? Watermark { get; init; }

    /// <summary>Who reads the narration; named in the film's tags. Empty for a film nobody narrates.</summary>
    public IReadOnlyList<Cueline.Artifacts.VoiceNarrator> Narrators { get; init; } = [];

    /// <summary>A card at the head of the film, or <c>null</c> for none.</summary>
    public BumperOptions? Bumper { get; init; }

    /// <summary>
    /// A slate at the end of the film, or <c>null</c> for none: a picture and a length, like the card.
    /// The plan has to know its length — see <c>FilmPlan.Build</c>'s <c>trailMs</c>.
    /// </summary>
    public BumperOptions? Outro { get; init; }

    /// <summary>
    /// A video of the project's own played first, before the card — <c>look.opening.video</c> — or
    /// <c>null</c> for none. Its length is film the plan has to count, like the card's.
    /// </summary>
    public DressingVideoOptions? OpeningVideo { get; init; }

    /// <summary>
    /// A video of the project's own played last, after the end slate — <c>look.closing.video</c> — or
    /// <c>null</c> for none. Its length is film the plan has to count, like the slate's.
    /// </summary>
    public DressingVideoOptions? ClosingVideo { get; init; }

    /// <summary>
    /// How much film comes before the first step: the opening video and the title card. What the
    /// plan was given as its lead-in, and what anything laid on the recording alone is moved back by.
    /// </summary>
    public int LeadInMs => (OpeningVideo?.Ms ?? 0) + (Bumper?.Ms ?? 0);

    /// <summary>
    /// Chapters written into the film file, so a player shows them on its timeline and in its menu.
    /// Empty for none.
    /// </summary>
    public IReadOnlyList<FilmChapter> Chapters { get; init; } = [];

    /// <summary>How insets look: border, shadow, fade, margin. See <see cref="InsetLook"/>.</summary>
    public InsetLook InsetLook { get; init; } = new();

    /// <summary>The insets to lay on the film, with their files found. Empty for none.</summary>
    public IReadOnlyList<InsetLayer> Insets { get; init; } = [];

    /// <summary>A track under the narration, ducked while the narrator speaks, or <c>null</c> for none.</summary>
    public MusicOptions? Music { get; init; }

    /// <summary>
    /// Where each clip step's video is on this machine, by step number. Every clip in the plan needs
    /// one; an HTML page has been filmed into a video by the time it is named here.
    /// </summary>
    public IReadOnlyDictionary<int, string> ClipFiles { get; init; } = new Dictionary<int, string>();

    /// <summary>
    /// The clip steps whose own sound is heard where they play (<c>Step.Clip(…, sound: true)</c>), each
    /// already known to carry sound. Empty for none: every clip plays silent, as it always did.
    /// </summary>
    public IReadOnlySet<int> ClipSounds { get; init; } = new HashSet<int>();
}

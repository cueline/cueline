namespace Cueline.Artifacts;

/// <summary>
/// How the finished film is encoded.
/// <para>
/// The picture's <b>size</b> is not here: it is <see cref="CaptureEntry"/>, because the recording is
/// captured at it and the film is cut to it, and two copies of one number drift apart into black
/// bars down the side of every film.
/// </para>
/// <para>
/// The defaults are a software encoder on purpose. A hardware one is far faster and produces
/// a different file on a different machine, which is exactly what nobody wants from a build — but
/// it is a reasonable thing to ask for, so see <see cref="Args"/>.
/// </para>
/// </summary>
internal sealed record EncodingEntry
{
    /// <summary>What encodes the picture.</summary>
    public string Codec { get; init; } = "libx264";

    /// <summary>How hard the encoder works, or <c>null</c> to say nothing about it.</summary>
    public string? Preset { get; init; } = "slow";

    /// <summary>
    /// Quality, lower being better, or <c>null</c> to say nothing about it. Ten keeps the browser's
    /// dithered dark gradients of boards and title cards as they were recorded; sixteen and eighteen
    /// smeared them into bands and blocks. With libx264 the cut also tunes x264 against that
    /// (adaptive quantisation for dark areas, a lighter deblocking filter) unless
    /// <see cref="Args"/> tunes x264 itself.
    /// <para>
    /// Null rather than a number is what a hardware encoder wants: <c>h264_nvenc</c> has no
    /// <c>-crf</c> at all and refuses the whole command when handed one.
    /// </para>
    /// </summary>
    public int? Crf { get; init; } = 10;

    /// <summary>Frames per second. Steady, whatever the recording did.</summary>
    public int Fps { get; init; } = 30;

    /// <summary>Narration is one voice; mono at this rate is indistinguishable and half the size.</summary>
    public string AudioBitrate { get; init; } = "192k";

    /// <summary>
    /// Anything else to hand ffmpeg, verbatim, after everything above.
    /// <para>
    /// The escape hatch, and the same shape as an engine's <see cref="EngineEntry.Args"/> — because
    /// no fixed set of settings survives contact with every encoder anyone might want. A card that
    /// wants <c>-cq 20 -rc vbr</c> says so here and sets <see cref="Crf"/> to null.
    /// </para>
    /// </summary>
    public string[] Args { get; init; } = [];

    /// <summary>
    /// What happens when the clapperboard is seen in the finished film: <c>"fail"</c> (the default)
    /// stops the render and sets the film aside, <c>"warn"</c> says so and carries on, <c>"off"</c>
    /// does not look.
    /// <para>
    /// The check looks for a flash towards magenta at the head of each take, which an application
    /// does not normally do on its own. An application that does — one that opens on a magenta
    /// screen and fades it out within the first second — is what <c>"warn"</c> and <c>"off"</c> are for.
    /// </para>
    /// </summary>
    public string SlateCheck { get; init; } = "fail";

    /// <summary>
    /// Versions made beside every film, for feeds rather than players: <c>"vertical"</c> (1080×1920 —
    /// Reels, Shorts, TikTok) and <c>"square"</c> (1080×1080 — LinkedIn). Each is the film reframed by
    /// a camera that follows what every step touched, with the subtitles burned in, because a feed
    /// plays without sound.
    /// <para>
    /// None unless asked for: each is one more encode of every film. <c>--formats</c> on the command
    /// line says it for one run instead.
    /// </para>
    /// </summary>
    public string[] Formats { get; init; } = [];

    /// <summary>
    /// Whether the finished film is read for secrets before it is called finished. See
    /// <see cref="SecretScanEntry"/>.
    /// </summary>
    public SecretScanEntry SecretScan { get; init; } = new();
}

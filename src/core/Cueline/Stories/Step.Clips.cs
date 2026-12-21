namespace Cueline;

public sealed partial class Step
{
    /// <summary>
    /// A video played full-frame in place of the screen — an animation, an intro, a board that
    /// moves — with the step's narration over it.
    /// <code>
    /// Step.Clip("{assets}/intro.webm")
    ///     .Cue("en", "Cueline turns a test into a film."),
    /// </code>
    /// <para>
    /// The file is found the way an inset's is: a bare name in the project's assets folder
    /// (<c>.cueline/assets</c> unless <c>paths.assets</c> says otherwise), <c>{assets}/…</c>, or an
    /// absolute path. mp4, webm, mov and gif are played as they are. An <c>.html</c> page is filmed
    /// first, frame by frame, for <paramref name="length"/> — which is how an animation an assistant
    /// wrote as HTML and CSS gets into a film without anybody opening a video editor.
    /// </para>
    /// <para>
    /// The clip lasts as long as the longer of itself and its narration: a clip shorter than its
    /// sentence holds its last frame, and one longer plays to its end. Its own sound is left out —
    /// the narration is the sound — unless <paramref name="sound"/> asks for it: then the clip is heard
    /// where it plays, the music goes down under it as it does under the narrator, and a clip step
    /// with no narration lets it speak for itself. That is how one film plays another, finished film
    /// in full. Nothing happens in the recording while it plays; the renderer splices it in where the
    /// step stands.
    /// </para>
    /// </summary>
    /// <param name="file">The video, or an HTML page to film.</param>
    /// <param name="length">
    /// How much of it to play, or <c>null</c> for all of a video and five seconds of a page.
    /// </param>
    /// <param name="sound">
    /// Whether the clip's own sound is heard. Only a video can have one: a page filmed for the clip
    /// has none, and asking for it there is refused.
    /// </param>
    public static Step Clip(string file, TimeSpan? length = null, bool sound = false)
    {
        if (string.IsNullOrWhiteSpace(file))
            throw new ArgumentException(
                "A clip needs a file to play. Name it relative to the project's assets folder, with " +
                "{assets}, or as an absolute path.",
                nameof(file));

        RequirePositive(length, "A clip has to last some time.");

        if (sound && Path.GetExtension(file.Trim()) is var extension
            && (extension.Equals(".html", StringComparison.OrdinalIgnoreCase) || extension.Equals(".htm", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException(
                $"The clip '{file.Trim()}' is a page, which is filmed without sound, so it has no sound to play. " +
                "Leave sound out, or play a video that carries its own sound.",
                nameof(sound));

        return new Step(StepKind.Clip, static () => Task.CompletedTask)
        {
            ClipFile = file.Trim(),
            ClipLength = length,
            ClipSound = sound,
            HoldsBeforeActing = false,
        };
    }

    /// <summary>
    /// A slate that lists the chapters still to come, each with how long it lasts — "What we will
    /// see" — made by Cueline when the film is cut.
    /// <code>
    /// Step.Agenda()
    ///     .Cue("en", "Here is what this film covers."),
    /// </code>
    /// <para>
    /// Nobody writes the page and nobody renders twice to learn the lengths. The chapters are the
    /// story's own <see cref="Chapter"/> calls after this step, in the language being cut, and their
    /// lengths are known the moment the film is planned — the narration has been measured by then and
    /// the recording made — so the slate is drawn after planning and before the one encode. The column
    /// of titles is as wide as the longest of them in that language, so no title wraps onto a second
    /// line while its neighbours fit on one.
    /// </para>
    /// <para>
    /// Otherwise it is a <see cref="Clip"/>: it takes a step number, is narrated, takes no time in the
    /// recording, and lasts as long as the longer of <paramref name="length"/> and its narration.
    /// Its heading and its page are the project's <c>look.agenda</c>.
    /// </para>
    /// </summary>
    /// <param name="length">
    /// How long the slate stays up, or <c>null</c> for <c>look.agenda.seconds</c>. Narration longer
    /// than that keeps it up longer.
    /// </param>
    public static Step Agenda(TimeSpan? length = null)
    {
        RequirePositive(length, "An agenda has to stay up some time.");

        return new Step(StepKind.Clip, static () => Task.CompletedTask)
        {
            IsAgenda = true,
            ClipLength = length,
            HoldsBeforeActing = false,
        };
    }

    /// <summary>Whether this is a slate of the chapters to come. See <see cref="Agenda"/>.</summary>
    public bool IsAgenda { get; private init; }

    /// <summary>The video a <see cref="StepKind.Clip"/> step plays, as the story named it.</summary>
    public string? ClipFile { get; private init; }

    /// <summary>How much of it to play, or <c>null</c> for the default. See <see cref="Clip"/>.</summary>
    public TimeSpan? ClipLength { get; private init; }

    /// <summary><see cref="ClipLength"/> in seconds.</summary>
    internal double? ClipSeconds => ClipLength?.TotalSeconds;

    /// <summary>Whether the clip's own sound is heard. See <see cref="Clip"/>.</summary>
    public bool ClipSound { get; private init; }

    private static void RequirePositive(TimeSpan? length, string why)
    {
        if (length is { } value && value <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(length), length, why);
    }
}

using System.Text.Json.Serialization;

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// What the finished film is made of: which stretches of which recordings survive, and where each
/// spoken clip lands once they have been joined.
/// <para>
/// Worked out as plain arithmetic, on its own, before ffmpeg is involved at all. The hard part of
/// cutting is not running the tool — it is that <b>removing picture moves everything after it</b>,
/// so a sentence placed by the clock of a raw recording ends up over the wrong screen. Doing the
/// mapping here means it can be checked without producing a film and watching it.
/// </para>
/// </summary>
/// <param name="Segments">What survives, in order — stretches of recordings, and clips spliced in.</param>
/// <param name="Clips">Every spoken paragraph, where it lands.</param>
/// <param name="Frames">A moment worth a still picture for each step.</param>
/// <param name="DurationMs">How long the film is.</param>
/// <param name="Insets">
/// The small pictures laid on the film and when, or <c>null</c> when no step shows one — absent
/// rather than empty, so a plan with none reads exactly as it did before insets existed.
/// </param>
/// <param name="TrailMs">
/// How much film comes after the last step — the end slate, when there is one — or <c>null</c> for
/// none. Part of <paramref name="DurationMs"/>; absent rather than zero, so a plan without an end
/// slate reads exactly as it did before there was one.
/// </param>
internal sealed partial record FilmPlan(
    IReadOnlyList<FilmSegment> Segments,
    IReadOnlyList<PlacedClip> Clips,
    IReadOnlyList<StepFrame> Frames,
    int DurationMs,
    IReadOnlyList<PlacedInset>? Insets = null,
    int? TrailMs = null)
{
    /// <summary>
    /// Where each step looked, in the finished film: what a camera that follows the action — the
    /// one the vertical and square versions are framed by — has to keep in view, and from when.
    /// <para>
    /// Not written into <c>plan.json</c>. It is a reading of the timeline's marks, which are
    /// already frozen there as input, and a plan that changed shape for a version only some projects
    /// ask for would change every conformance case for none of them.
    /// </para>
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<CameraTarget> Targets { get; init; } = [];

    /// <summary>
    /// Where each clip step's clip lands in the finished film and how long it plays there, by step
    /// number. Read by the cut to lay a clip's own sound where its picture plays
    /// (<c>Step.Clip(…, sound: true)</c>). Not written into <c>plan.json</c>, like <see cref="Targets"/>:
    /// the segments already say it, for anyone who adds them up.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyDictionary<int, (int AtMs, int Ms)> ClipsAt { get; init; } = new Dictionary<int, (int AtMs, int Ms)>();

    /// <summary>
    /// How much film comes before the first segment: the title card and whatever opens the film.
    /// </summary>
    [JsonIgnore]
    internal int LeadInMs => DurationMs - (TrailMs ?? 0) - Segments.Sum(s => s.DurationMs);

    /// <summary>
    /// What a <see cref="FilmSegment"/> playing an agenda slate names as its clip. The slate has no
    /// file of the story's: Cueline draws it once the plan says how long every chapter is.
    /// </summary>
    public const string AgendaClip = "{agenda}";

    /// <summary>
    /// How long a clip lasts when nothing says — no length was measured, none was asked for, and
    /// nothing is said over it.
    /// </summary>
    public const int DefaultClipMs = 5000;

    /// <summary>
    /// A breath after the narration of a clip that is shorter than its sentence, so the next step
    /// does not begin on the last syllable.
    /// </summary>
    public const int ClipTailMs = 300;

    /// <summary>
    /// Works out the cut for one language.
    /// <para>
    /// The film begins where the instruction begins, not where the recording did: everything before
    /// the first step that survives — launching, navigating, signing in — is dropped, and so is
    /// everything after the last step, which is only the browser closing. A take with no surviving
    /// step contributes nothing.
    /// </para>
    /// </summary>
    /// <param name="timeline">What the recorder wrote down, take by take.</param>
    /// <param name="steps">The story as it was read, for the words and what to trim.</param>
    /// <param name="voice">The narration, or <c>null</c> for a silent film.</param>
    /// <param name="language">Which language this film is for.</param>
    /// <param name="paragraphPauseMs">The breath between paragraphs.</param>
    /// <param name="pictureWidth">How wide the recording is, for working out a close-up's frame.</param>
    /// <param name="pictureHeight">How tall it is.</param>
    /// <param name="leadInMs">
    /// How much film comes before the first step — the title card, when there is one.
    /// <para>
    /// Given here rather than added on afterwards by whatever puts the card there. Everything the
    /// plan hands out is a moment in the finished film: where a sentence is spoken, where a still
    /// picture is taken, how long the whole thing lasts. Shifting those in one place cannot be
    /// half-done; shifting them in three eventually is, and the symptom is subtitles that drift by
    /// exactly the length of the card.
    /// </para>
    /// </param>
    /// <param name="slateFoundAtMs">
    /// Where the clapperboard was found in each take's video, by take number, in that file's own
    /// milliseconds. A take it was not found in is left alone.
    /// </param>
    /// <param name="clipMs">
    /// How long each clip step's video is, by step number, as far as anybody measured — or <c>null</c>.
    /// A clip whose length is missing here lasts as long as it was asked to, or as its narration.
    /// </param>
    /// <param name="trailMs">
    /// How much film comes after the last step — the end slate, when there is one. Given here for the
    /// same reason as <paramref name="leadInMs"/>: how long the film is belongs to the plan.
    /// </param>
    /// <param name="wordByWord">
    /// Whether the subtitles follow the narrator word by word: each placed clip then carries its words
    /// as the viewer reads them, with when each is said (<see cref="PlacedClip.Words"/>).
    /// </param>
    public static FilmPlan Build(
        TimelineDocument timeline,
        StepsDocument steps,
        VoiceDocument? voice,
        string language,
        int paragraphPauseMs,
        IReadOnlyDictionary<int, int>? slateFoundAtMs = null,
        int leadInMs = 0,
        int pictureWidth = 0,
        int pictureHeight = 0,
        IReadOnlyDictionary<int, int>? clipMs = null,
        int trailMs = 0,
        bool wordByWord = false)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(steps);

        if (timeline.Takes.Sum(t => t.Steps.Count) == 0)
            throw new RenderException(
                $"Story '{steps.Slug}' recorded no steps, so there is nothing to cut. A run that " +
                "failed partway leaves a timeline like this one.");

        var segments = new List<FilmSegment>();
        var kept = new List<TakenStep>();

        var clips = steps.Steps
            .Where(s => s.N is not null && s.Kind == ClipKind && (s.Clip is not null || s.Agenda == true))
            .ToDictionary(s => s.N!.Value);

        foreach (var take in timeline.Takes)
        {
            var aligned = Align(take, slateFoundAtMs);
            var surviving = ClearOfSlate(
                aligned.Steps.Where(s => s.N > steps.SkipUntilStep),
                SlateGoneAt(take, slateFoundAtMs));

            if (surviving.Count == 0)
                continue;

            // A clip step's moment in the recording is a placeholder: nothing on screen belongs to
            // it. That moment comes out like off-camera work, and the clip goes in its place.
            var spliced = surviving.Where(s => clips.ContainsKey(s.N)).ToList();
            var cuts = spliced.Count == 0
                ? aligned.Cuts
                : [.. aligned.Cuts, .. spliced.Select(s => new TimelineCutEntry(s.StartMs, s.EndMs))];

            segments.AddRange(Splice(
                Keep(take.N, surviving[0].StartMs, surviving[^1].EndMs, cuts),
                spliced.Select(s => (s.StartMs, new FilmSegment(
                    take.N, 0, ClipLength(clips[s.N], clipMs, voice, language), Clip: clips[s.N].Clip ?? AgendaClip, ClipStep: s.N)))));

            kept.AddRange(surviving.Select(step => new TakenStep(take.N, step)));
        }

        if (kept.Count == 0)
            throw new RenderException(
                $"Story '{steps.Slug}' cuts everything up to step {steps.SkipUntilStep}, which is all " +
                "of it. Nothing would be left to watch.");

        if (pictureWidth > 0 && pictureHeight > 0)
            segments = Shots(segments, kept, steps, pictureWidth, pictureHeight);

        var clock = new Clock(segments, leadInMs);
        var insets = Lay(kept, steps, clock);

        return new FilmPlan(
            segments,
            Place(kept, steps, voice, language, paragraphPauseMs, clock, wordByWord),
            Frame(kept, steps, clock, segments, pictureWidth, pictureHeight),
            clock.Total + Math.Max(0, trailMs),
            insets.Count == 0 ? null : insets,
            trailMs > 0 ? trailMs : null)
        {
            Targets = Aim(kept, clock, segments, pictureWidth, pictureHeight),
            ClipsAt = clock.Clips,
        };
    }
}

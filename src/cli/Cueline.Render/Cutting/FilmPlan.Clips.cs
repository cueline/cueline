using Cueline.Artifacts;
using Cueline.Render.Speech;

namespace Cueline.Render;

internal sealed partial record FilmPlan
{
    /// <summary>What a clip step is called in <c>steps.json</c>.</summary>
    private const string ClipKind = "clip";

    /// <summary>
    /// Puts each clip among the stretches of its take, where its step stood: before the first
    /// stretch that begins at or after it.
    /// </summary>
    private static List<FilmSegment> Splice(
        List<FilmSegment> taken,
        IEnumerable<(int AtMs, FilmSegment Clip)> clips)
    {
        var spliced = new List<FilmSegment>();
        var pending = new Queue<(int AtMs, FilmSegment Clip)>(clips.OrderBy(c => c.AtMs));

        foreach (var segment in taken)
        {
            while (pending.Count > 0 && pending.Peek().AtMs <= segment.FromMs)
                spliced.Add(pending.Dequeue().Clip);

            spliced.Add(segment);
        }

        spliced.AddRange(pending.Select(p => p.Clip));

        return spliced;
    }

    /// <summary>
    /// How long a clip lasts in the film: the longer of the clip itself and what is said over it.
    /// <para>
    /// A clip cut off mid-animation because the sentence ended reads as a mistake, and a sentence
    /// cut off because the clip did is one. So neither is: a short clip holds its last frame until
    /// the narrator is done, with a breath after, and a long one plays out under silence.
    /// </para>
    /// </summary>
    private static int ClipLength(StepEntry step, IReadOnlyDictionary<int, int>? clipMs, VoiceDocument? voice, string language)
    {
        var own = clipMs is not null && clipMs.TryGetValue(step.N!.Value, out var measured) && measured > 0
            ? measured
            : step.ClipSeconds is { } seconds ? FfmpegValues.Ms(seconds) : 0;

        var said = voice is not null
            && voice.Languages.TryGetValue(language, out var spoken)
            && spoken.Steps.FirstOrDefault(s => s.N == step.N) is { Ms: > 0 } narration
                ? narration.Ms + ClipTailMs
                : 0;

        var length = Math.Max(own, said);

        return length > 0 ? length : DefaultClipMs;
    }

    /// <summary>
    /// Where each step's inset lies in the finished film: the whole of the step, from the moment it
    /// begins to the moment the next one does.
    /// <para>
    /// A picture that is to be taken during the run and was not — a run that was not filmed — is
    /// left out rather than shown as an empty frame.
    /// </para>
    /// </summary>
    private static List<PlacedInset> Lay(IReadOnlyList<TakenStep> kept, StepsDocument steps, Clock clock)
    {
        var placed = new List<PlacedInset>();

        foreach (var (take, step) in kept)
        {
            if (steps.Steps.FirstOrDefault(s => s.N == step.N)?.Inset is not { } inset)
                continue;

            if (inset.Source == CaptureSource && step.Inset is null)
                continue;

            if (Span(clock, take, step) is not ({ } from, { } to) || to <= from)
                continue;

            placed.Add(new PlacedInset(step.N, from, to - from, inset, inset.Source == CaptureSource ? step.Inset : null));
        }

        return placed;
    }

    /// <summary>What an inset taken during the run is called in <c>steps.json</c>.</summary>
    private const string CaptureSource = "capture";

    /// <summary>
    /// Puts every paragraph where it belongs in the finished film. A step's narration starts when
    /// the step does; paragraphs follow one another with a breath between them.
    /// </summary>
    private static List<PlacedClip> Place(
        IReadOnlyList<TakenStep> kept,
        StepsDocument steps,
        VoiceDocument? voice,
        string language,
        int paragraphPauseMs,
        Clock clock,
        bool wordByWord)
    {
        var placed = new List<PlacedClip>();

        if (voice is null || !voice.Languages.TryGetValue(language, out var spoken))
            return placed;

        var byStep = spoken.Steps.ToDictionary(s => s.N);

        foreach (var (take, step) in kept)
        {
            // A clip step's sentence starts with its clip, not at its placeholder in the recording —
            // which is cut out, and would take the sentence with it.
            var begins = clock.Clip(step.N)?.AtMs ?? clock.At(take, step.StartMs);

            if (!byStep.TryGetValue(step.N, out var narration) || begins is not { } start)
                continue;

            var written = Said(steps, step.N, language);
            var at = start;

            for (var i = 0; i < narration.Clips.Count; i++)
            {
                var clip = narration.Clips[i];

                // The step number and the text come along, so subtitles and the written page need
                // nothing but this plan.
                var text = i < written.Count ? written[i] : string.Empty;

                // The words as the viewer reads them, each when the narrator says it — only when the
                // subtitles follow the narrator.
                var words = wordByWord && text.Length > 0 && clip.Words is { Count: > 0 } said
                    ? WordTimes.Align(text, said, clip.Ms)
                    : null;

                placed.Add(new PlacedClip(step.N, clip.File, at, clip.Ms, text) { Words = words });

                at += clip.Ms + paragraphPauseMs;
            }
        }

        return placed;
    }

    private static IReadOnlyList<string> Said(StepsDocument steps, int number, string language)
        => steps.Steps.FirstOrDefault(s => s.N == number)?.Lines?.GetValueOrDefault(language)?.Cues ?? [];
}

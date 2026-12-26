using System.Diagnostics;

using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// Plays a story on a stage and writes down what happened.
/// <para>
/// This is the third of the four things that make a film. The story was read without a browser, the
/// speech was synthesised from it, and now the picture is recorded <b>against</b> that speech: each
/// step holds until its sentence is over. Reversing the two — recording first and fitting words
/// afterwards — is what makes a sped-up test rather than an instructional film, and no amount of
/// editing recovers the difference.
/// </para>
/// </summary>
public static class Playback
{
    /// <summary>Plays every step in order and returns where each one landed in the video.</summary>
    public static async Task<Timeline> PlayAsync(
        this IScene stage,
        IEnumerable<Step> story,
        PlayOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(story);

        options ??= new PlayOptions();

        var steps = new List<TimelineStep>();
        var cuts = new List<TimelineCut>();
        var clock = FilmClock.Start(options.RecordingStartedAt);
        var number = 0;
        var position = 0;

        // Whatever was touched before the story began — an arrangement that clicked something — is
        // not the first step's. Left in place, a Still that touched nothing would be framed and
        // pictured on a control pressed before the film started.
        stage.Marks.Take();

        foreach (var step in story)
        {
            cancellationToken.ThrowIfCancellationRequested();

            position++;

            int? numbered = step.Kind == StepKind.OffCamera ? null : number + 1;

            // The filter writes which step this was onto whatever the step throws, and catches
            // nothing: the project's own exception reaches the test framework as it was thrown, and
            // the run that asked for a failure report reads the step back (FailureFile).
            try
            {
                // Before anything else the step does, and whether or not it runs: a cover is a promise
                // about what the film will not show, and the step that makes the data appear is usually
                // the very one that asks for it.
                RedactionOrigin.Step = numbered is { } n ? $"step {n}" : $"off-camera step at position {position}";

                if (step.Redactions.Count > 0)
                    await stage.RedactAsync(step.Redactions, cancellationToken);

                if (step.Kind == StepKind.OffCamera)
                {
                    await OffCameraAsync(step, clock, stage, cuts);
                    continue;
                }

                number++;

                if (step.Condition?.Invoke() == false)
                    continue;

                steps.Add(await PlayAsync(step, number, clock, stage, options, cancellationToken));
            }
            catch (Exception ex) when (FailureFile.Mark(ex, step, numbered, position))
            {
                throw;
            }
        }

        return new Timeline(steps, cuts);
    }

    /// <summary>
    /// Runs one step and reports the span it occupies in the film. The span begins when the step
    /// begins, because that is when its sentence begins, and ends once both the action and the
    /// sentence are done.
    /// </summary>
    private static async Task<TimelineStep> PlayAsync(
        Step step,
        int number,
        FilmClock clock,
        IScene stage,
        PlayOptions options,
        CancellationToken cancellationToken)
    {
        // With no narrator to keep time with, what a step does on its words is done first, in the
        // order the words are said, and outside the step's span — so a measuring run measures the
        // action alone. First is also where they fall in a film: a step's action ends with its
        // sentence, so a word said in the sentence is said before the action has done its work.
        var timed = options.WordMarks is not null;

        if (!timed && step.Kind != StepKind.Clip)
        {
            foreach (var name in SaidOrder(step))
                await step.WordActions[name]();
        }

        var start = clock.Now;

        // A clip is spliced in by the renderer from its own file, so the recording has nothing to
        // show for it and spends no time on it: no waiting for the narrator, no beat. Its place on
        // the timeline is all it needs — that is where the clip goes, and where its sentence starts.
        if (step.Kind == StepKind.Clip)
        {
            var picture = await CaptureAsync(step, options, stage, cancellationToken);

            return new TimelineStep(number, start, start, clock.Now, stage.Marks.Take(), picture);
        }

        // Beside the action, not before or after it: the word may come while the step waits for its
        // sentence, or while the cursor travels.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var words = timed && step.WordActions.Count > 0
            ? OnTheWordsAsync(step, number, start, clock, options, stop.Token)
            : Task.CompletedTask;

        TimeSpan acted;
        StepStill? still;
        InsetPicture? inset;

        try
        {
            var owed = OwedToTheNarrator(step, number, options);
            var timing = step.Timing ?? options.Timing;

            if (timing == ActionTiming.ActLast && owed > TimeSpan.Zero)
                await Task.Delay(owed, cancellationToken);

            // Auto: spent by the camera at the step's first pointer action, if it has one.
            using (timing == ActionTiming.Auto && owed > TimeSpan.Zero ? PointerCue.Arm(owed) : null)
                await step.Action();

            // Noted before any waiting: this is the moment the screen has settled on what the step
            // did, and the only one worth a still picture of it.
            acted = clock.Now;

            // The guide's still, on a run that takes its own: at the moment a film's still would be
            // pulled out — the hold over and a breath for the page to paint — with the light still on.
            still = await TakeStillAsync(step, number, stage, options, cancellationToken);

            // Taken after that moment is noted, so a photograph that takes a while does not move the
            // still picture of the step.
            inset = await CaptureAsync(step, options, stage, cancellationToken);

            // Every word is said within the step, which lasts as long as its sentence.
            await words;
        }
        catch
        {
            // The step's own failure is the one to report. Words not yet said are not said on a page
            // that is being torn down, and whatever they throw on the way out is not reported.
            await stop.CancelAsync();
            _ = words.ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
            throw;
        }

        await WaitForTheNarratorAsync(number, start, clock, options, cancellationToken);

        // Whatever the step asked for on top, once everything it was waiting for is done. The words
        // running out is not the same as the screen being finished — see Step.Hold. A step whose
        // still was taken has already waited it out.
        if (step.HoldDuration > TimeSpan.Zero && still is null)
            await Task.Delay(step.HoldDuration, cancellationToken);

        // A beat before moving on, so a change on screen is seen rather than replaced.
        if (stage.Tempo.PauseAfterStep > TimeSpan.Zero)
            await Task.Delay(stage.Tempo.PauseAfterStep, cancellationToken);

        // The light goes out last of all — after the beat, not when the action finished.
        //
        // Because a still picture of this step is taken a moment after the action, and a light
        // released any earlier is caught halfway through fading: a picture dimmed by some arbitrary
        // fraction, which reads as a fault in the renderer rather than as emphasis. Released here,
        // every picture is either lit or not, and the fade falls in the gap before the next step
        // where there is nothing to watch anyway.
        //
        // A step that lit nothing — every Still() — releases nothing of its own, so explaining
        // a whole screen finds that screen undimmed. That falls out of the previous step having
        // released its light here.
        await stage.ReleaseLookAsync(cancellationToken);

        // Emptied here, so the next step starts with a clear list. A close-up lasts as long as the
        // step it belongs to, which is why none of these carry a time of their own.
        return new TimelineStep(number, start, acted, clock.Now, stage.Marks.Take(), inset, still);
    }

    /// <summary>
    /// Does what a step does on each of its marked words, each when the narrator says it — counted
    /// from the start of the step, which is when its sentence starts. A word the narration has no
    /// time for (a voice file older than the mark) is done at once.
    /// </summary>
    private static async Task OnTheWordsAsync(
        Step step, int number, TimeSpan start, FilmClock clock, PlayOptions options, CancellationToken cancellationToken)
    {
        var times = options.WordMarks?.GetValueOrDefault(number);

        TimeSpan Due(string name) => times is not null && times.TryGetValue(name, out var at) ? at : TimeSpan.Zero;

        foreach (var (name, action) in step.WordActions.OrderBy(a => Due(a.Key)))
        {
            var wait = start + Due(name) - clock.Now;

            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            await action();
        }
    }

    /// <summary>
    /// The names of a step's marked words in the order its first narrated language says them, then
    /// any the narration does not mark (which reading the story does not let through).
    /// </summary>
    private static IEnumerable<string> SaidOrder(Step step)
    {
        var said = step.Languages
            .Select(step.CuesFor)
            .FirstOrDefault(cues => cues.Count > 0) ?? [];

        var order = said
            .SelectMany(WordMarks.Read)
            .Select(mark => mark.Name)
            .Where(step.WordActions.ContainsKey)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return order.Concat(step.WordActions.Keys.Where(name => !order.Contains(name, StringComparer.Ordinal)));
    }

    /// <summary>
    /// Takes a step's still for the guide, or nothing on a run that does not take its own.
    /// </summary>
    private static async Task<StepStill?> TakeStillAsync(
        Step step, int number, IScene stage, PlayOptions options, CancellationToken cancellationToken)
    {
        if (options.TakeStill is not { } take)
            return null;

        await Task.Delay(step.HoldDuration + StillSettle, cancellationToken);
        await stage.RefreshRedactionAsync(cancellationToken);

        return await take(number, stage.Marks.Peek());
    }

    /// <summary>
    /// The breath after the action a film's still is pulled out at (the plan's settle), so a still
    /// taken during the run shows the same moment: the light faded in, the suggestions arrived.
    /// </summary>
    internal static readonly TimeSpan StillSettle = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// Takes the picture a step's inset asked to be taken during the run, or nothing when it asked
    /// for none or this run is not filmed.
    /// </summary>
    private static async Task<InsetPicture?> CaptureAsync(
        Step step, PlayOptions options, IScene stage, CancellationToken cancellationToken)
    {
        if (!options.CaptureInsets || step.InsetFrame?.Source.TakeOn is not { } take)
            return null;

        // Covered in the inset as in the film: it is photographed from the same screen.
        await stage.RefreshRedactionAsync(cancellationToken);

        return await take(stage)
            ?? throw new CuelineException(
                "An inset's capture returned no picture. A function handed to InsetSource.Capture has " +
                "to return one — the film has a frame waiting for it.");
    }

    /// <summary>
    /// How long a step may wait on the screen as it is, so that its action ends together with the
    /// sentence rather than beginning with it — spent before the step (<see cref="ActionTiming.ActLast"/>),
    /// at its first pointer action (<see cref="ActionTiming.Auto"/>) or not at all.
    /// <para>
    /// This is what someone giving an instruction does: they say "click Add above the list", and the
    /// click lands as they finish saying it. It is not what someone showing something does — they
    /// show it, then talk about it — which is why a step that never reaches for the pointer does not
    /// wait under <see cref="ActionTiming.Auto"/>.
    /// </para>
    /// <para>
    /// Needs both numbers — how long the sentence lasts, and how long the action takes — so it is
    /// zero until a run has been measured. A step marked <see cref="Step.Fleeting"/> never waits: it
    /// is looking for something that will not still be there.
    /// </para>
    /// </summary>
    private static TimeSpan OwedToTheNarrator(Step step, int number, PlayOptions options)
    {
        if (!step.HoldsBeforeActing
            || options.ActionDurations?.TryGetValue(number, out var action) != true
            || options.Narration?.TryGetValue(number, out var narration) != true)
            return TimeSpan.Zero;

        return narration > action ? narration - action : TimeSpan.Zero;
    }

    /// <summary>
    /// Holds a finished step on screen until its sentence is over. A step whose action already
    /// outlasted the narration waits for nothing — the narrator is behind, and the film does not
    /// stall to let them catch up.
    /// </summary>
    private static async Task WaitForTheNarratorAsync(
        int number,
        TimeSpan start,
        FilmClock clock,
        PlayOptions options,
        CancellationToken cancellationToken)
    {
        if (options.Narration?.TryGetValue(number, out var narration) != true)
            return;

        var remaining = narration - (clock.Now - start);

        if (remaining > TimeSpan.Zero)
            await Task.Delay(remaining, cancellationToken);
    }

    /// <summary>
    /// Runs work the viewer never sees and marks the span it took, so the renderer can lift it out
    /// of the picture and pull everything after it back by the same amount.
    /// <para>
    /// Played at setting-up speed, and with nothing composed around it. The span is going to be
    /// removed from the film, so every pause spent making it followable is spent on frames that are
    /// thrown away — and a spotlight lit here would be lit on something the viewer never sees, in
    /// the frame that the cut lands on.
    /// </para>
    /// </summary>
    private static async Task OffCameraAsync(Step step, FilmClock clock, IScene stage, List<TimelineCut> cuts)
    {
        var from = clock.Now;

        using (stage.Hurry())
            await step.Action();

        // Whatever the setting-up touched on screen is not this film's. Marks are what a close-up is
        // framed on, and left here they would belong to the first step that IS filmed — which showed
        // up as a still opening shot closing in on a button nobody had pressed on camera.
        stage.Marks.Take();

        cuts.Add(new TimelineCut(from, clock.Now));
    }

    /// <summary>
    /// A clock that reads zero at the first frame of the video, not at the first step. Anything that
    /// happened between the two — launching, navigating, signing in off camera — is already in the
    /// file, and every number written down here has to be measured from the same zero the renderer
    /// will use when it cuts.
    /// </summary>
    private sealed class FilmClock
    {
        private readonly Stopwatch _since = Stopwatch.StartNew();
        private readonly long _leadInMs;

        private FilmClock(long leadInMs) => _leadInMs = leadInMs;

        public static FilmClock Start(DateTimeOffset? recordingStartedAt)
        {
            var leadIn = recordingStartedAt is { } startedAt
                ? DateTimeOffset.UtcNow - startedAt
                : TimeSpan.Zero;

            return new FilmClock(leadIn > TimeSpan.Zero ? (long)leadIn.TotalMilliseconds : 0);
        }

        // Whole milliseconds, as the files count them.
        public TimeSpan Now => TimeSpan.FromMilliseconds(_leadInMs + _since.ElapsedMilliseconds);
    }
}

namespace Cueline;

/// <summary>Everything a run needs to know beyond the steps themselves.</summary>
public sealed record PlayOptions
{
    /// <summary>
    /// When the video file began, if that was before this run started.
    /// <para>
    /// Playwright starts recording when the browser context is created, not when the first step
    /// runs, so anything between the two — launching, navigating, signing in off camera — is
    /// already in the file. Telling the recorder when the file began is what keeps every number in
    /// the timeline measured from the same zero as the video itself.
    /// </para>
    /// <para>
    /// Left unset, the run assumes recording began with it, which is right for the ordinary case
    /// where the context is created immediately beforehand.
    /// </para>
    /// </summary>
    public DateTimeOffset? RecordingStartedAt { get; init; }

    /// <summary>
    /// How long the narration of each step lasts, by step number — the whole point of synthesising
    /// speech first. A step whose action finishes early waits here until its sentence is over,
    /// so the picture follows the narrator instead of the narrator chasing the picture.
    /// <para>
    /// <b>One recording serves every language</b>, so these have to be the longest of the
    /// languages, not one language's own. A picture cut to fit the English would leave the German
    /// still talking over the next screen.
    /// </para>
    /// <para>
    /// Left unset, steps take exactly as long as their actions take. That is what happens before
    /// any speech exists — and it is why a film has to be rendered twice from cold: once to learn
    /// how long the sentences are, once to sit properly on them.
    /// </para>
    /// </summary>
    public IReadOnlyDictionary<int, TimeSpan>? Narration { get; init; }

    /// <summary>
    /// How long each step's action takes, by step number, measured by an earlier run that was not
    /// filmed.
    /// <para>
    /// With this, an instruction waits <b>before</b> acting rather than after: the narrator starts,
    /// the pointer moves, and the two finish together. Without it the action happens at once and
    /// the viewer watches a still screen until the sentence ends. Which steps count as instructions
    /// is <see cref="Timing"/>.
    /// </para>
    /// <para>
    /// Left unset, steps act immediately. That is also what a measuring run itself does, since it
    /// is the thing producing these numbers.
    /// </para>
    /// </summary>
    public IReadOnlyDictionary<int, TimeSpan>? ActionDurations { get; init; }

    /// <summary>
    /// Where a step's action falls in its sentence when the step does not say (<see cref="Step.Timing"/>):
    /// the project's <c>look.timing</c>. <see cref="ActionTiming.Auto"/> unless set — an instruction
    /// through the pointer lands as its sentence ends, anything else shows as its sentence starts.
    /// Needs <see cref="ActionDurations"/> and <see cref="Narration"/> to wait at all.
    /// </summary>
    public ActionTiming Timing { get; init; } = ActionTimings.Default;

    /// <summary>
    /// When the narrator says each word a step marks with <c>[[at:name|words]]</c>, from the start
    /// of the step — by step number, then by name. A filmed run does the step's
    /// <see cref="Step.At(string, Func{Task})"/> at that moment, beside the step's own action.
    /// <para>
    /// Left unset — a plain test, the measuring run, the guide's pictures — a step does every word's
    /// action at once, in order, before its own: there is no narrator to keep time with.
    /// </para>
    /// </summary>
    public IReadOnlyDictionary<int, IReadOnlyDictionary<string, TimeSpan>>? WordMarks { get; init; }

    /// <summary>
    /// Whether a step's inset that takes its picture during the run (<see cref="InsetSource.Capture"/>)
    /// takes it. On for a filmed run, off otherwise: a plain test run has nobody to show it to, and
    /// a photograph per step is time a test does not need to spend.
    /// </summary>
    public bool CaptureInsets { get; init; }

    /// <summary>
    /// Takes the still picture of a step for the written guide, or <c>null</c> to take none — which is
    /// every run but <c>cueline render --frames-only</c>: a film's stills are pulled out of the film.
    /// <para>
    /// Handed the step's number and the boxes it touched, so the control can be photographed on its
    /// own beside the screen. Called once the step's action has settled — after its hold, if it has
    /// one — and after every cover is brought up to date.
    /// </para>
    /// </summary>
    public Func<int, IReadOnlyList<Mark>, Task<StepStill>>? TakeStill { get; init; }
}

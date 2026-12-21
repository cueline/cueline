namespace Cueline;

/// <summary>
/// One position in a story — an action together with everything that is said over it, in every
/// language the story ships in.
/// <para>
/// <b>Step numbers come from list positions.</b> The first <see cref="StepKind.Action"/> or
/// <see cref="StepKind.Still"/> in the list is step 1, the next is step 2, and so on. Nothing is
/// numbered by hand, so inserting a step in the middle renumbers everything by itself and no
/// narration line is stranded on the wrong step.
/// </para>
/// <para>
/// <b>Narration must be readable without a browser.</b> The pipeline synthesises the voice track
/// before anything is recorded, so the story is built once on a fresh instance with no page
/// attached. Everything that touches the page therefore belongs inside the action lambda and
/// nowhere else; code that reaches for a page object outside one will fail this read — which is
/// the point, because it would have failed synthesis too.
/// </para>
/// </summary>
public sealed partial class Step
{
    private Step(StepKind kind, Func<Task> action)
    {
        Kind = kind;
        Action = action;
    }

    /// <summary>A step that does something on screen — the common case.</summary>
    public static Step Do(Func<Task> action)
        => new(StepKind.Action, action ?? throw new ArgumentNullException(nameof(action)));

    /// <summary>
    /// A step with no action: the viewer waits on a still frame for the length of the sentence.
    /// This is how you explain what a screen is for, rather than only how to click through it.
    /// </summary>
    public static Step Still() => new(StepKind.Still, static () => Task.CompletedTask);

    /// <summary>
    /// Work the viewer has no reason to watch. It runs, but it takes no step number, carries no
    /// narration, and <b>its duration is cut out of the finished video</b>: the recorder notes the
    /// span it occupied and the renderer removes it, pulling everything after it back by that much.
    /// Without this, a minute of waiting for a background job sat in the middle of the film as
    /// a motionless screen.
    /// </summary>
    public static Step OffCamera(Func<Task> action)
        => new(StepKind.OffCamera, action ?? throw new ArgumentNullException(nameof(action)));

    /// <summary>
    /// Whole parts of other stories, played to put the application into the state this film is about
    /// — a sign-in, a company created so that the film can be about invoicing it.
    /// <para>
    /// Written once and used twice: the same list of steps is a film of its own when it is spliced
    /// in on camera, and setting-up when it comes through here. What differs is only what the viewer
    /// is shown, which is the one thing that should differ.
    /// </para>
    /// <code>
    /// Step.OffCamera(SignIn.Steps(Stage), NewCompany.Steps(Stage)),
    /// </code>
    /// <para>
    /// Everything that off-camera work already means applies to the whole run of them: it takes no
    /// step number, its narration is never said, and the span it occupies is cut out of the finished
    /// video. It is also played <b>at setting-up speed</b> — see <see cref="IScene.Hurry"/> — because
    /// nobody is going to see it.
    /// </para>
    /// <para>
    /// Several parts make <b>one</b> cut rather than one each, which is what they are: one stretch
    /// the viewer never sees. A step inside them that is switched off by <see cref="When"/> is
    /// skipped here as well.
    /// </para>
    /// </summary>
    public static Step OffCamera(params IEnumerable<Step>[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        // Flattened now rather than when the step runs. The story is read once, without a browser,
        // and this is that reading: a part built lazily would be enumerated during the recording
        // instead, which is when a mistake in it costs a whole take.
        var steps = parts
            .Select((part, n) => part ?? throw new ArgumentException(
                $"Part {n + 1} of {parts.Length} handed to OffCamera is null.", nameof(parts)))
            .SelectMany(part => part)
            .ToList();

        var offCamera = new Step(StepKind.OffCamera, async () =>
        {
            foreach (var step in steps)
            {
                if (step.Condition?.Invoke() == false)
                    continue;

                await step.Action();
            }
        });

        // A part that covers something on camera covers it off camera too. Its data stays on screen
        // after the setting-up is cut out — the signed-in name in the corner of every later step.
        foreach (var step in steps)
            offCamera._redactions.AddRange(step._redactions);

        return offCamera;
    }

    /// <summary>What this position is. See <see cref="StepKind"/>.</summary>
    public StepKind Kind { get; }

    /// <summary>The work itself. Never invoked while the story is being read.</summary>
    public Func<Task> Action { get; }

    /// <summary>
    /// Whether the step runs at all. <c>null</c> means always. A skipped step <b>keeps its
    /// number</b> — narration and timings are keyed by step number, so renumbering around
    /// a skipped step would move every sentence after it onto the wrong action.
    /// </summary>
    public Func<bool>? Condition { get; private set; }

    /// <summary>Run this step only when the condition holds. Does not affect numbering.</summary>
    public Step When(Func<bool> condition)
    {
        Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        return this;
    }

    /// <summary>What this step covers from now on. See <see cref="Redact(Redaction)"/>.</summary>
    public IReadOnlyList<Redaction> Redactions => _redactions;

    private readonly List<Redaction> _redactions = [];

    /// <summary>
    /// Covers something from this step to the end of the story — in the film, the guide's pictures
    /// and every inset. See <see cref="Redaction"/>; a browser story usually writes
    /// <c>.Redact(() =&gt; Profile.Email)</c>.
    /// <para>
    /// Covered only on a run somebody watches — a film, or the guide's pictures. A plain test run
    /// injects nothing, like the cursor.
    /// </para>
    /// </summary>
    public Step Redact(Redaction redaction)
    {
        ArgumentNullException.ThrowIfNull(redaction);

        _redactions.Add(redaction);

        return this;
    }

    private void RefuseOffCamera(string why)
    {
        if (Kind == StepKind.OffCamera)
            throw new InvalidOperationException(why);
    }
}

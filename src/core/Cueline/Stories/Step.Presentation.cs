using System.Text.RegularExpressions;

namespace Cueline;

public sealed partial class Step
{
    /// <summary>
    /// Whether this step may wait at all, so that its action ends together with its sentence. True
    /// unless <see cref="Fleeting"/> says otherwise; when it may, <see cref="Timing"/> and the
    /// project's <c>look.timing</c> say where the wait is spent.
    /// </summary>
    public bool HoldsBeforeActing { get; private set; } = true;

    /// <summary>
    /// Act at once, without waiting for the narrator to catch up.
    /// <para>
    /// For anything that will not still be there in a moment — a toast, a message that fades by
    /// itself. Waiting first and looking afterwards finds nothing, and the step fails on an element
    /// that was on screen when the step began.
    /// </para>
    /// </summary>
    public Step Fleeting()
    {
        HoldsBeforeActing = false;
        return this;
    }

    /// <summary>
    /// Where this step's action falls in its sentence, or <c>null</c> for the project's
    /// <c>look.timing</c>. See <see cref="ActFirst"/> and <see cref="ActLast"/>.
    /// </summary>
    public ActionTiming? Timing { get; private set; }

    /// <summary>
    /// Act as the sentence starts, whatever the project's <c>look.timing</c> says — for a step that
    /// clicks to show something the sentence then talks about, such as opening a tab and describing
    /// what is in it. Rarely needed: a step that does not move the pointer already acts first.
    /// </summary>
    public Step ActFirst()
    {
        Timing = ActionTiming.ShowFirst;
        return this;
    }

    /// <summary>
    /// Wait so that the action ends with the sentence, whatever the project's <c>look.timing</c> says
    /// — for an instruction carried out without the pointer, such as a key press the sentence
    /// announces. Rarely needed: a step that moves the pointer already acts last.
    /// </summary>
    public Step ActLast()
    {
        Timing = ActionTiming.ActLast;
        return this;
    }

    /// <summary>Whether the camera closes in on this step. See <see cref="CloseUp"/>.</summary>
    public bool ClosesUp { get; private set; }

    /// <summary>
    /// How long the step stays on screen after its action and its sentence are both done. Zero for
    /// almost every step. See <see cref="Hold"/>.
    /// </summary>
    public TimeSpan HoldDuration { get; private set; }

    private static readonly TimeSpan MaxHold = TimeSpan.FromMilliseconds(int.MaxValue);

    /// <summary>
    /// Close in on what this step touches.
    /// <para>
    /// For the steps where the detail is the point: a small control, a field in a long form, a value
    /// that changed. A tutorial watched on a phone is a 1920-wide screen in a 400-wide window, and
    /// the thing being pointed at is forty pixels of it.
    /// </para>
    /// <para>
    /// <b>Asked for, never guessed.</b> A camera that decided for itself would close in on the
    /// step that says "look at the whole calendar" and crop away the calendar.
    /// </para>
    /// <para>
    /// The frame is the <b>whole</b> of what the step touched, held for the whole step — one shot,
    /// not a camera chasing each click. A step that fills five fields scattered down a page
    /// therefore barely closes in at all, which is the right answer: there is nothing there that
    /// a close-up would help with.
    /// </para>
    /// </summary>
    public Step CloseUp()
    {
        RefuseOffCamera(
            "An off-camera step cannot be a close-up: its time is cut out of the film, so there " +
            "would be nothing to close in on.");

        ClosesUp = true;

        return this;
    }

    /// <summary>
    /// How long the step stays on screen <b>after</b> everything else it was waiting for — its
    /// action, and the sentence said over it.
    /// <para>
    /// For the case where the words run out before the screen has finished: a list that slides in,
    /// a chart that draws itself, a dialog that fades. Without it the film moves on mid-animation,
    /// which reads as a cut in the wrong place rather than as pace.
    /// </para>
    /// <para>
    /// Time rather than a condition, because this is about what a viewer needs to see, and a page
    /// that has finished animating looks the same to the browser a moment before it has. A step that
    /// must <b>wait for something to be true</b> waits inside its own action, where there is an
    /// <c>await</c>.
    /// </para>
    /// <para>
    /// It adds to the step; it does not replace the wait for the narrator. Nothing else moves: the
    /// still picture is still taken shortly after the action, so a held step gets its picture before
    /// the hold rather than at the end of it.
    /// </para>
    /// </summary>
    /// <param name="duration">How much longer to stay.</param>
    public Step Hold(TimeSpan duration)
    {
        RefuseOffCamera(
            "An off-camera step cannot be held: its time is cut out of the film, so holding it "
            + "would only make the recording longer and the film exactly as it was.");

        if (duration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(duration), duration, "A step cannot be held for less than no time.");

        // The files count a hold in whole milliseconds of an int.
        if (duration > MaxHold)
            throw new ArgumentOutOfRangeException(
                nameof(duration), duration, $"A step cannot be held for longer than {MaxHold}.");

        HoldDuration = duration;

        return this;
    }

    /// <summary>The small picture this step shows in a corner of the film, or <c>null</c>. See <see cref="Inset"/>.</summary>
    public StepInset? InsetFrame { get; private set; }

    /// <summary>
    /// Shows a small picture in a corner of the film for as long as this step lasts — what a setting
    /// looks like while the narration talks about it, the element a selector finds while the code
    /// that finds it is on screen, a slide beside the screen it explains.
    /// <code>
    /// Step.Still()
    ///     .Cue("en", "With highlight set to dim, everything around the target goes dark.")
    ///     .Inset("{assets}/look-dim.png", InsetPosition.TopRight, size: 0.3, caption: "look.highlight: dim"),
    ///
    /// Step.Do(() => Editor.ShowAsync("search-box.cs"))
    ///     .Cue("en", "This is the search box on the page.")
    ///     .Inset(InsetSource.Element(() => Shop.SearchBox), InsetPosition.Right),
    /// </code>
    /// <para>
    /// Laid on when the film is cut, with a thin border and a shadow, fading in as the step begins and
    /// out as it ends. The recording itself is untouched, so the same take can be cut with or without
    /// it. Where it goes and how large it is default to the project's <c>look.inset</c> settings;
    /// the arguments here override them for one step.
    /// </para>
    /// <para>
    /// One per step. The caption is not translated — put words in the narration and keep the caption
    /// to what is the same in every language: a setting's name, a file, a selector.
    /// </para>
    /// </summary>
    /// <param name="source">
    /// What to show: a file (a plain string works — a picture or a video, by extension), or
    /// a picture taken during the run with <see cref="InsetSource.Capture"/>.
    /// </param>
    /// <param name="position">Where, or <c>null</c> for <c>look.inset.position</c>.</param>
    /// <param name="size">
    /// How wide, as a share of the film's width (<see cref="MinInsetSize"/> to
    /// <see cref="MaxInsetSize"/>), or <c>null</c> for <c>look.inset.size</c>.
    /// </param>
    /// <param name="caption">A line under the picture, or <c>null</c> for none.</param>
    public Step Inset(InsetSource source, InsetPosition? position = null, double? size = null, string? caption = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        RefuseOffCamera(
            "An off-camera step cannot show an inset: its time is cut out of the film, so the " +
            "picture would never be seen.");

        if (InsetFrame is not null)
            throw new InvalidOperationException(
                "This step already shows an inset. A step shows at most one; a second picture belongs " +
                "to a step of its own.");

        if (size is { } share && (double.IsNaN(share) || share < MinInsetSize || share > MaxInsetSize))
            throw new ArgumentOutOfRangeException(
                nameof(size), size, $"An inset is between {MinInsetSize} and {MaxInsetSize} of the film's width.");

        InsetFrame = new StepInset(
            source, position, size, string.IsNullOrWhiteSpace(caption) ? null : caption.Trim());

        return this;
    }

    /// <summary>The smallest share of the film's width an inset can take.</summary>
    public const double MinInsetSize = 0.05;

    /// <summary>The largest share of the film's width an inset can take.</summary>
    public const double MaxInsetSize = 0.9;

    /// <summary>What this step is called in a link to it, or <c>null</c> for its number. See <see cref="Anchor"/>.</summary>
    public string? AnchorId { get; private set; }

    /// <summary>
    /// Names this step for links into the written guide: <c>guide.html#&lt;slug&gt;-&lt;id&gt;</c>, and the
    /// same anchor in every Markdown export.
    /// <code>
    /// Step.Do(() => Reports.ExportAsync())
    ///     .Cue("en", "Export the report as CSV.")
    ///     .Anchor("export-csv"),
    /// </code>
    /// <para>
    /// For the step a "?" button in the application links to. Without a name a step's anchor is its
    /// number — <c>&lt;slug&gt;-step-7</c> — which stays put across renders and languages, and moves
    /// when a step is inserted before it. A named step keeps its anchor whatever is added around it.
    /// </para>
    /// </summary>
    /// <param name="id">Lower-case letters, digits and hyphens, unique in the story.</param>
    public Step Anchor(string id)
    {
        RefuseOffCamera(
            "An off-camera step cannot be linked to: it is in neither the film nor the guide.");

        if (string.IsNullOrWhiteSpace(id) || !IsAnchor(id.Trim()))
            throw new ArgumentException(
                $"\"{id}\" cannot be an anchor. Use lower-case letters, digits and single hyphens, such as \"export-csv\".",
                nameof(id));

        AnchorId = id.Trim();

        return this;
    }

    /// <summary>Lower-case letters and digits in words joined by single hyphens.</summary>
    private static bool IsAnchor(string id) => AnchorPattern().IsMatch(id);

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex AnchorPattern();
}

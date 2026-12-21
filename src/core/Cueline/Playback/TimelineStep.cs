namespace Cueline;

/// <summary>
/// One numbered step's place in the film.
/// <para>
/// A step that was skipped by its condition has no entry at all. That is deliberate and it is what
/// tells the renderer not to place its narration either: a sentence about something that did not
/// happen is worse than silence.
/// </para>
/// </summary>
/// <param name="Number">Which step this is.</param>
/// <param name="Start">When it begins — which is also when its narration begins.</param>
/// <param name="ActionEnd">
/// When the action itself finished, before any waiting for the narrator.
/// <para>
/// Recorded separately because it is the only moment at which the screen is settled and still
/// showing what the step did. The end of the step is not: by then the next one may already be
/// moving. A still picture taken at the wrong one of these shows the result of an action next to
/// a cursor on its way somewhere else.
/// </para>
/// </param>
/// <param name="End">When the step gives way to the next, narration and beat included.</param>
/// <param name="Marks">
/// The boxes this step touched, in the picture's own pixels. Empty for a step that touched nothing
/// — every <see cref="Step.Still"/>, and any step that only waited for something. See
/// <see cref="Cueline.Marks"/>.
/// </param>
/// <param name="Inset">
/// The picture the step's inset took during the run, or <c>null</c> when it took none — see
/// <see cref="InsetSource.Capture"/>. Written beside the timeline as a file of its own.
/// </param>
/// <param name="Still">
/// The still pictures taken for the guide during the run, or <c>null</c> — every run but a
/// frames-only one. See <see cref="PlayOptions.TakeStill"/>.
/// </param>
public sealed record TimelineStep(
    int Number,
    TimeSpan Start,
    TimeSpan ActionEnd,
    TimeSpan End,
    IReadOnlyList<Mark> Marks,
    InsetPicture? Inset = null,
    StepStill? Still = null)
{
    /// <summary><see cref="Start"/> in whole milliseconds.</summary>
    internal int StartMs => (int)Start.TotalMilliseconds;

    /// <summary><see cref="ActionEnd"/> in whole milliseconds.</summary>
    internal int ActionEndMs => (int)ActionEnd.TotalMilliseconds;

    /// <summary><see cref="End"/> in whole milliseconds.</summary>
    internal int EndMs => (int)End.TotalMilliseconds;
}

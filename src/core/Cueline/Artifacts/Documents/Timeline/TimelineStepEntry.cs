namespace Cueline.Artifacts;

/// <summary>
/// One numbered step's span within its take. A step skipped by its condition has no entry, which is
/// what tells the renderer not to place its narration either.
/// </summary>
/// <param name="N">Which step this is.</param>
/// <param name="StartMs">When it begins — which is also when its narration begins.</param>
/// <param name="ActionEndMs">
/// When the action itself finished, before any waiting for the narrator. The only moment at which
/// the screen is settled on what the step did, and therefore the only one worth a still picture.
/// </param>
/// <param name="EndMs">When the step gives way to the next, narration and beat included.</param>
/// <param name="Marks">
/// The boxes this step touched, in the picture's own pixels — what a close-up is framed on. Absent
/// for a step that touched nothing.
/// </param>
/// <param name="Inset">
/// The picture this step's inset took during the run, or absent when it took none.
/// </param>
internal sealed record TimelineStepEntry(
    int N,
    int StartMs,
    int ActionEndMs,
    int EndMs,
    IReadOnlyList<TimelineMarkEntry>? Marks = null,
    TimelineInsetEntry? Inset = null);

namespace Cueline;

/// <summary>
/// What happened, and when — the recorder's account of a run, handed to the renderer so it can put
/// the narration in the right places and cut out what nobody should see.
/// <para>
/// Every time is measured from the moment recording began. A run can span more than one take,
/// and splitting these onto each take's own file is <see cref="Artifacts.TimelineFile"/>'s job — the
/// recorder has no business knowing that the browser was replaced underneath it.
/// </para>
/// </summary>
/// <param name="Steps">Where each numbered step landed, in order.</param>
/// <param name="Cuts">The spans to remove from the finished film.</param>
public sealed record Timeline(
    IReadOnlyList<TimelineStep> Steps,
    IReadOnlyList<TimelineCut> Cuts);

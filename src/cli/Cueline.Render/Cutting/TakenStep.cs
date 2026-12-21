using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>A step, and the take it was recorded in.</summary>
internal sealed record TakenStep(int Take, TimelineStepEntry Step);

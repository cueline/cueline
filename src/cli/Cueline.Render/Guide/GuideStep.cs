namespace Cueline.Render;

/// <summary>One step on the page, in order, with its pictures — or none, for a step with no screen of its own.</summary>
/// <param name="N">Which step this is.</param>
/// <param name="Pictures">Its pictures, or <c>null</c>.</param>
internal sealed record GuideStep(int N, StepPictures? Pictures);

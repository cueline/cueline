namespace Cueline.Render;

/// <summary>
/// A step, the moment in the finished film worth a still picture of it, and where in that picture
/// the thing it acted on is.
/// </summary>
/// <param name="N">Which step.</param>
/// <param name="AtMs">When, in the finished film.</param>
/// <param name="Control">
/// Where the control is within the frame, or <c>null</c> when the step touched nothing worth
/// cropping to. See <see cref="ControlBox"/>.
/// </param>
internal sealed record StepFrame(int N, int AtMs, ControlBox? Control = null);

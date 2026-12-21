namespace Cueline.Render;

/// <summary>
/// What one step looked at, for a camera that follows the action: when it began and when its action
/// finished, in the finished film, and every box it touched as shares of the picture shown — which
/// may lie partly outside it, when the step touched something the close-up does not show.
/// </summary>
/// <param name="N">Which step.</param>
/// <param name="AtMs">When the step begins, in the finished film.</param>
/// <param name="ActionMs">When its action had finished — the click, the last key.</param>
/// <param name="Boxes">What it touched, in the order it touched them.</param>
/// <param name="Aspect">The width of the picture shown over its height, for turning shares back into pixels.</param>
internal sealed record CameraTarget(int N, int AtMs, int ActionMs, IReadOnlyList<ControlBox> Boxes, double Aspect);

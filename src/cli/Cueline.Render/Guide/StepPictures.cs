using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// The pictures of one step: the screen it happened on, and — when the step touched something —
/// that thing on its own, cropped from the same frame.
/// </summary>
/// <param name="Screen">The whole frame.</param>
/// <param name="Control">The control, or <c>null</c> when the step touched nothing worth cropping to.</param>
internal sealed record StepPictures(string Screen, string? Control)
{
    /// <summary>The pictures of step <paramref name="n"/> in the page's picture folder, named as a frames-only run names them.</summary>
    public static StepPictures In(string frames, int n, bool hasControl)
        => new($"{frames}/{StillsFile.ScreenName(n)}", hasControl ? $"{frames}/{StillsFile.ControlName(n)}" : null);
}

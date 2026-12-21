namespace Cueline.Artifacts;

/// <summary>
/// A picture an inset took during the run: the file it was written to, beside the timeline, its
/// size, and the box to draw on it.
/// </summary>
/// <param name="File">Where the picture is, relative to the folder the timeline is in.</param>
/// <param name="Width">How wide it is, in its own pixels.</param>
/// <param name="Height">How tall.</param>
/// <param name="Highlight">The box to draw on it, in its own pixels, or absent for none.</param>
/// <param name="Density">How many of its pixels make one pixel of the page, or absent for one.</param>
internal sealed record TimelineInsetEntry(
    string File,
    int Width,
    int Height,
    TimelineMarkEntry? Highlight = null,
    double? Density = null);

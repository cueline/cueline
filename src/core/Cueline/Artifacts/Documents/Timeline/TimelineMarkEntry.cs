namespace Cueline.Artifacts;

/// <summary>One box a step touched, in the picture's own pixels.</summary>
internal sealed record TimelineMarkEntry(int X, int Y, int W, int H);

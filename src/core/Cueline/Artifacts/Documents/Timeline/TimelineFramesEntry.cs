namespace Cueline.Artifacts;

/// <summary>How well the browser kept up while a take was recorded from its screencast.</summary>
/// <param name="Fps">The rate the take was written at.</param>
/// <param name="Received">How many frames the browser sent.</param>
/// <param name="Dropped">How many were not written, because an earlier one already had their place on the clock.</param>
/// <param name="Repeated">How many places on the clock were filled with the picture before, because no frame came.</param>
/// <param name="LongestGapMs">The longest wait between two frames from the browser.</param>
internal sealed record TimelineFramesEntry(int Fps, int Received, int Dropped, int Repeated, int LongestGapMs);

namespace Cueline.Render;

/// <summary>What the smoothness check found in a film.</summary>
/// <param name="Frames">How many frames of recorded stretches were read.</param>
/// <param name="Moving">How many of them moved.</param>
/// <param name="Stutters">Repeats on a beat, in the film's milliseconds.</param>
/// <param name="Freezes">Pictures held in the middle of motion, in the film's milliseconds.</param>
internal sealed record SmoothnessReport(
    int Frames,
    int Moving,
    IReadOnlyList<Stutter> Stutters,
    IReadOnlyList<Freeze> Freezes)
{
    /// <summary>Whether nothing jerks.</summary>
    public bool Clean => Stutters.Count == 0 && Freezes.Count == 0;
}

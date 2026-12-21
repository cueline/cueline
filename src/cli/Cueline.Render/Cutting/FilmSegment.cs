namespace Cueline.Render;

/// <summary>A stretch of one recording that survives, in that recording's own milliseconds.</summary>
/// <param name="Take">Which recording it comes from.</param>
/// <param name="FromMs">Where it starts in that recording.</param>
/// <param name="ToMs">Where it ends.</param>
/// <param name="Shot">
/// How much of the picture this stretch shows, or <c>null</c> for all of it. A stretch is split
/// wherever this changes, so within one the frame never moves — a close-up is a shot, not a camera
/// chasing the cursor.
/// </param>
/// <param name="Clip">
/// The video this stretch plays instead of the recording, as the story named it, or <c>null</c> for
/// a stretch of the recording. A clip's <see cref="FromMs"/> is zero and its <see cref="ToMs"/> is
/// how long it lasts in the film.
/// </param>
/// <param name="ClipStep">The clip step this stretch stands for, or <c>null</c>.</param>
internal sealed record FilmSegment(
    int Take,
    int FromMs,
    int ToMs,
    Framing? Shot = null,
    string? Clip = null,
    int? ClipStep = null)
{
    /// <summary>How long it lasts.</summary>
    public int DurationMs => ToMs - FromMs;
}

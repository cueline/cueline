namespace Cueline.Render;

/// <summary>
/// One stretch of a film made of other films: a stretch of a finished film, a filmed slate, or a still.
/// </summary>
/// <param name="File">The video, or the picture for a still.</param>
/// <param name="FromMs">Where the stretch starts in it.</param>
/// <param name="ToMs">Where it ends.</param>
/// <param name="Still">Whether <paramref name="File"/> is a picture, held for the stretch's length.</param>
/// <param name="HasAudio">Whether it carries sound; one that does not is given silence of its length.</param>
/// <param name="Subtitles">The WebVTT beside it, whose cues in the stretch go along, or <c>null</c>.</param>
internal sealed record CompilationPiece(
    string File,
    int FromMs,
    int ToMs,
    bool Still = false,
    bool HasAudio = false,
    string? Subtitles = null)
{
    /// <summary>How long it lasts in the joined film.</summary>
    public int DurationMs => ToMs - FromMs;
}

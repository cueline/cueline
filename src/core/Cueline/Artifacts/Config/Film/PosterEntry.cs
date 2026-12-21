namespace Cueline.Artifacts;

/// <summary>
/// The film's cover: <c>"look": { "poster": { "at": 3 } }</c>.
/// <para>
/// A frame of the film rather than a picture of its own, because the frame worth showing is already
/// in the film, in the right language, and every cut gets its own.
/// </para>
/// </summary>
internal sealed record PosterEntry
{
    /// <summary>
    /// Which frame, in seconds from the start of the finished film. Pick a moment when the title
    /// stands still: a frame taken while it fades in becomes the film's face.
    /// </summary>
    public double At { get; init; } = 2.5;
}

namespace Cueline.Render;

/// <summary>Everything the camera's path is worked out from.</summary>
/// <param name="FilmWidth">How wide the finished film is.</param>
/// <param name="FilmHeight">How tall.</param>
/// <param name="WindowWidth">How wide the camera's window is.</param>
/// <param name="WindowHeight">How tall.</param>
/// <param name="Fps">Frames per second of the film.</param>
/// <param name="DurationMs">How long the film is.</param>
/// <param name="Aims">Where to look, and from when.</param>
/// <param name="Snaps">The moments the window jumps rather than glides: every cut in the film.</param>
internal sealed record CameraScene(
    int FilmWidth,
    int FilmHeight,
    int WindowWidth,
    int WindowHeight,
    int Fps,
    int DurationMs,
    IReadOnlyList<CameraAim> Aims,
    IReadOnlyList<int> Snaps);

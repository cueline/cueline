namespace Cueline.Render;

/// <summary>Frames repeated on a beat while the picture moves.</summary>
/// <param name="FromMs">The first repeat.</param>
/// <param name="ToMs">The last repeat.</param>
/// <param name="Repeats">How many frames were repeats.</param>
/// <param name="Every">One frame in how many was a repeat.</param>
internal sealed record Stutter(int FromMs, int ToMs, int Repeats, int Every);

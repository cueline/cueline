namespace Cueline.Render;

/// <summary>
/// A track under the narration: <see cref="Volume"/> while nobody speaks, <see cref="DuckTo"/> while the
/// narrator does, with a fade of <see cref="FadeMs"/> each way.
/// </summary>
/// <param name="File">The track, as a path that can be opened from here. Looped if it is shorter than the film.</param>
/// <param name="Volume">How loud it plays between sentences, as a share of the track's own loudness.</param>
/// <param name="DuckTo">How loud it plays under a sentence, the same way.</param>
/// <param name="FadeMs">How long it takes to go down before a sentence and to come back after one.</param>
internal sealed record MusicOptions(string File, double Volume, double DuckTo, int FadeMs);

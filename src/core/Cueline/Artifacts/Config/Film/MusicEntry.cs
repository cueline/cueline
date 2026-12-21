namespace Cueline.Artifacts;

/// <summary>
/// Music under the narration: <c>"look": { "music": { "file": "theme.mp3", "volume": 0.25, "duckTo": 0.06 } }</c>.
/// <para>
/// It goes down when the narrator speaks and comes back in the pauses. When is worked out from the
/// plan — every sentence's start and end is known before ffmpeg starts — rather than by ear, so the
/// same film ducks the same way every time.
/// </para>
/// </summary>
internal sealed record MusicEntry
{
    /// <summary>
    /// The track: a bare name is looked for in the assets folder; <c>{assets}/…</c>, <c>{root}/…</c> and
    /// absolute paths mean what they say. Looped when it is shorter than the film.
    /// </summary>
    public string File { get; init; } = string.Empty;

    /// <summary>How loud it plays while nobody speaks, as a share of the track's own loudness (0 to 1).</summary>
    public double Volume { get; init; } = 0.25;

    /// <summary>How loud it plays under the narration, the same way (0 to <see cref="Volume"/>).</summary>
    public double DuckTo { get; init; } = 0.06;

    /// <summary>How long it takes to go down before a sentence and to come back after one, in milliseconds.</summary>
    public int FadeMs { get; init; } = 400;
}

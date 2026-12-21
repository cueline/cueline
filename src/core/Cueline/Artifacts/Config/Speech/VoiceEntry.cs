namespace Cueline.Artifacts;

/// <summary>
/// Which engine reads a language, and in whose voice:
/// <c>{ "engine": "azure", "voice": "en-US-AvaNeural", "rate": "-8%" }</c>.
/// </summary>
/// <param name="Engine"><c>piper</c>, <c>azure</c>, <c>elevenlabs</c>, <c>google</c>, or an engine in <c>"engines"</c>.</param>
/// <param name="Voice">The voice as the engine names it — <c>cueline voices</c> lists them.</param>
internal sealed record VoiceEntry(string Engine, string Voice)
{
    /// <summary>
    /// How fast it is read: <c>"-8%"</c>, <c>"+10%"</c>, or a multiplier such as <c>"0.92"</c>.
    /// Understood by <c>azure</c>, <c>elevenlabs</c> and <c>google</c>.
    /// </summary>
    public string? Rate { get; init; }

    /// <summary>A speaking style such as <c>"cheerful"</c> — only <c>azure</c> voices that have styles.</summary>
    public string? Style { get; init; }

    /// <summary>Which model speaks — only <c>elevenlabs</c>; <c>eleven_multilingual_v2</c> when left out.</summary>
    public string? Model { get; init; }

    /// <summary>
    /// The voice as the speech cache knows it, when that is not what <see cref="Voice"/> and the
    /// settings would make it — for moving from an engine of one's own to a built-in one that sounds
    /// the same, without paying to say everything again. Left out, nearly always.
    /// </summary>
    public string? CacheAs { get; init; }
}

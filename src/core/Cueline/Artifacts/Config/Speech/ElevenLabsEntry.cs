namespace Cueline.Artifacts;

/// <summary>What only the built-in ElevenLabs engine reads: <c>"elevenlabs": { "dictionary": true }</c>.</summary>
internal sealed record ElevenLabsEntry
{
    /// <summary>
    /// Whether the lexicon is also kept as a pronunciation dictionary on the ElevenLabs account and
    /// attached to every request. On unless turned off; it needs a lexicon, and a key allowed to
    /// manage pronunciation dictionaries.
    /// </summary>
    public bool Dictionary { get; init; } = true;
}

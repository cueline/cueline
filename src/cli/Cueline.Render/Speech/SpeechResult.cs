using Cueline.Artifacts;

namespace Cueline.Render.Speech;

/// <summary>What came back with the audio, beyond the audio itself.</summary>
/// <param name="Words">When each word is said, or <c>null</c> when the engine did not say.</param>
internal sealed record SpeechResult(IReadOnlyList<VoiceWord>? Words)
{
    /// <summary>The audio alone.</summary>
    public static SpeechResult Nothing { get; } = new(Words: null);
}

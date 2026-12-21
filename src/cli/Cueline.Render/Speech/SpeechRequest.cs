using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

/// <summary>One paragraph to say, as an engine receives it.</summary>
/// <param name="Line">The paragraph, made ready for this engine.</param>
/// <param name="Voice">Who says it, and how.</param>
/// <param name="Language">The language it is said in.</param>
/// <param name="OutputPath">Where the audio goes.</param>
internal sealed record SpeechRequest(SpokenLine Line, VoiceChoice Voice, Language Language, string OutputPath)
{
    /// <summary>Whether to ask the service when each word is said, where it can tell.</summary>
    public bool WordTimings { get; init; }
}

using Cueline.Render.Spoken;

namespace Cueline.Render.Speech;

/// <summary>Something that turns a sentence into an audio file.</summary>
internal interface ISpeechEngine
{
    /// <summary>What it writes, without the dot.</summary>
    string Extension { get; }

    /// <summary>
    /// The voice as the speech cache keys it. An engine whose voices can change under the same name
    /// adds what tells them apart.
    /// </summary>
    ValueTask<string> CacheVoiceAsync(VoiceChoice voice, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(voice);

        return ValueTask.FromResult(voice.CacheVoice);
    }

    /// <summary>Says one paragraph into a file.</summary>
    Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken cancellationToken);

    /// <summary>
    /// Says one paragraph into a file, with whatever else the project chose for the voice — its pace,
    /// its style, its model. An engine that understands none of that has nothing to do here: by
    /// default this is the plain call with the voice's name.
    /// </summary>
    Task SpeakAsync(string text, VoiceChoice voice, Language language, string outputPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(voice);

        return SpeakAsync(text, voice.Voice, language, outputPath, cancellationToken);
    }

    /// <summary>
    /// What this engine can say beyond plain text, for one voice — phonemes, spelling, another
    /// language. By default nothing: the lexicon reaches it as text already replaced.
    /// </summary>
    SpeechCapabilities CapabilitiesFor(VoiceChoice voice) => SpeechCapabilities.None;

    /// <summary>
    /// What this engine would be sent for a paragraph, as text a person can read — SSML, or the text
    /// itself — without sending anything. <c>cueline lexicon show</c> prints it.
    /// </summary>
    string Preview(SpokenLine line, VoiceChoice voice, Language language)
    {
        ArgumentNullException.ThrowIfNull(line);

        return line.PlainText;
    }

    /// <summary>
    /// Says a paragraph made ready for this engine by <see cref="SpeechAdapter"/>. An engine that
    /// reads only text is handed <see cref="SpokenLine.PlainText"/> — for a paragraph with nothing
    /// special in it, exactly the text it was always handed.
    /// </summary>
    async Task<SpeechResult> SpeakAsync(SpeechRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await SpeakAsync(request.Line.PlainText, request.Voice, request.Language, request.OutputPath, cancellationToken);

        return SpeechResult.Nothing;
    }
}

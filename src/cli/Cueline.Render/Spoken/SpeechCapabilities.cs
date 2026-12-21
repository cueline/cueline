namespace Cueline.Render.Spoken;

/// <summary>
/// What one engine can do with a paragraph beyond reading its text. Each engine says it per voice —
/// Azure switches language only with a multilingual voice, ElevenLabs takes phonemes only from one
/// model — and <see cref="SpeechAdapter"/> uses exactly what is there and nothing else.
/// </summary>
/// <param name="Alias">Says one text in place of another (<c>&lt;sub alias&gt;</c>). Without it the text is simply replaced; it sounds the same.</param>
/// <param name="Phonemes">Takes a pronunciation in IPA (<c>&lt;phoneme&gt;</c>).</param>
/// <param name="PhonemesSingleWordOnly">Takes phonemes only for one word at a time, not for a phrase.</param>
/// <param name="Spell">Reads a word letter by letter (<c>&lt;say-as interpret-as="characters"&gt;</c>).</param>
/// <param name="Language">Reads a few words in another language (<c>&lt;lang xml:lang&gt;</c>).</param>
/// <param name="SayAs">Knows dates, times, numbers and telephone numbers (<c>&lt;say-as&gt;</c>).</param>
/// <param name="Pause">Pauses inside a paragraph (<c>&lt;break&gt;</c>).</param>
/// <param name="Emphasis">Stresses a word (<c>&lt;emphasis&gt;</c>).</param>
/// <param name="MaxPauseMs">The longest pause it makes inside a paragraph, or <c>null</c> for no limit of its own.</param>
internal sealed record SpeechCapabilities(
    bool Alias = false,
    bool Phonemes = false,
    bool PhonemesSingleWordOnly = false,
    bool Spell = false,
    bool Language = false,
    bool SayAs = false,
    bool Pause = false,
    bool Emphasis = false,
    int? MaxPauseMs = null)
{
    /// <summary>Text only: what Piper and every program a project defines get.</summary>
    public static SpeechCapabilities None { get; } = new();
}

using Cueline.Render.Speech;

namespace Cueline.Cli;

/// <summary>
/// The speech engines a project can name, and a voice to start with for each — so the question
/// "which voice?" has an answer to accept, not a catalogue to go and read.
/// <para>
/// Only the choice is recorded here. How each engine is run is the engine's business, set up under
/// <c>"engines"</c> or built into the renderer.
/// </para>
/// </summary>
internal static class VoiceChoices
{
    /// <summary>The engines, the default first, with what each one means for whoever picks it.</summary>
    public static IReadOnlyList<(string Name, string Meaning)> Engines { get; } =
    [
        ("piper", "free, offline, no account — runs on this machine"),
        ("azure", "Azure AI Speech: natural neural voices; needs an Azure key"),
        ("elevenlabs", "ElevenLabs: very natural voices; needs an ElevenLabs key"),
        ("google", "Google Cloud Text-to-Speech; needs a Google Cloud key"),
        ("openai", "OpenAI text to speech: natural voices, every language; needs an OpenAI key"),
        ("windows", "free, offline, no account — the voices installed in Windows; Windows only; check Microsoft's terms before publishing"),
        ("cueline-voice", "free, offline, no account — the Cueline Voice program on this computer; needs an NVIDIA GPU"),
    ];

    /// <summary>The engines' names in a sentence: "piper, azure, elevenlabs, google, openai, windows or cueline-voice".</summary>
    public static string EngineNames(string last = "or")
        => $"{string.Join(", ", Engines.Take(Engines.Count - 1).Select(e => e.Name))} {last} {Engines[^1].Name}";

    /// <summary>
    /// Where the key a cloud engine needs is read from — never <c>cueline.json</c>, which is committed —
    /// or <c>null</c> for an engine that needs none.
    /// </summary>
    public static string? KeyNote(string engine) => engine switch
    {
        CloudEngines.Azure => $"{Secret.AzureKey.Name} and {Secret.AzureRegion.Name}",
        CloudEngines.ElevenLabs => Secret.ElevenLabsKey.Name,
        CloudEngines.Google => $"{Secret.GoogleKey.Name} (or {Secret.GoogleCredentials.Name})",
        CloudEngines.OpenAi => $"{Secret.OpenAiKey.Name} (or {Secret.OpenAiKey.Vendor})",
        _ => null,
    } is { } names
        ? $"{names}, from the environment or from: dotnet user-secrets set <name> <value> --id {SpeechSecrets.DefaultStore}"
        : null;

    // At the revision Cueline downloads them from, these cards say "fine-tuned from the lessac voice".
    private static readonly string[] FromLessac =
        ["pl_PL-gosia-medium", "de_DE-thorsten-medium", "fr_FR-siwis-medium", "es_ES-davefx-medium"];

    /// <summary>What to check before publishing a film read by this voice, or <c>null</c> when there is nothing to say.</summary>
    public static string? Caution(string engine, string voice)
        => engine == CloudEngines.Windows ? WindowsSpeechEngine.PublishingNotice
            : engine == CloudEngines.OpenAi ? CloudEngines.OpenAiNotice
            : engine == "piper" && FromLessac.Contains(voice, StringComparer.Ordinal)
                ? $"{voice} was fine-tuned from the Lessac voice, whose training data is licensed for research only; check before publishing."
                : null;

    private static readonly Dictionary<string, Dictionary<string, string>> Suggested = new(StringComparer.Ordinal)
    {
        ["piper"] = new(StringComparer.Ordinal)
        {
            ["en"] = "en_US-ljspeech-high",
            ["pl"] = "pl_PL-gosia-medium",
            ["de"] = "de_DE-thorsten-medium",
            ["fr"] = "fr_FR-siwis-medium",
            ["es"] = "es_ES-davefx-medium",
        },
        ["azure"] = new(StringComparer.Ordinal)
        {
            ["en"] = "en-US-AvaNeural",
            ["pl"] = "pl-PL-AgnieszkaNeural",
            ["de"] = "de-DE-KatjaNeural",
            ["fr"] = "fr-FR-DeniseNeural",
            ["es"] = "es-ES-ElviraNeural",
        },
        ["google"] = new(StringComparer.Ordinal)
        {
            ["en"] = "en-US-Neural2-F",
            ["pl"] = "pl-PL-Wavenet-A",
            ["de"] = "de-DE-Neural2-A",
            ["fr"] = "fr-FR-Neural2-A",
            ["es"] = "es-ES-Neural2-A",
        },
        ["cueline-voice"] = new(StringComparer.Ordinal)
        {
            ["en"] = "cv-f1",
            ["pl"] = "cv-f1",
        },
        ["windows"] = new(StringComparer.Ordinal)
        {
            ["en"] = "Zira",
            ["pl"] = "Paulina",
            ["de"] = "Hedda",
            ["fr"] = "Hortense",
            ["es"] = "Helena",
        },
    };

    /// <summary>
    /// What to know before typing a voice of this engine that has none to suggest, or <c>null</c>.
    /// </summary>
    public static string? VoiceNote(string engine)
        => engine == CloudEngines.ElevenLabs
            ? "Type the voice id of a voice in your ElevenLabs \"My Voices\"; cueline voices --engine elevenlabs lists them. "
                + "ElevenLabs default voices stop working after 31 December 2026, so none is suggested."
            : null;

    /// <summary>
    /// A voice to suggest for this engine and language, or an empty string when there is none to
    /// suggest and the voice has to be typed. OpenAI voices speak every language, so marin is suggested
    /// for all of them. ElevenLabs gets none: its default voices stop working after 31 December 2026,
    /// and every other voice belongs to an account (<see cref="VoiceNote"/>).
    /// </summary>
    public static string Suggest(string engine, Language language)
    {
        if (engine == CloudEngines.OpenAi)
            return "marin";

        return Suggested.TryGetValue(engine, out var voices) && voices.TryGetValue(language.Primary, out var voice)
            ? voice
            : string.Empty;
    }
}

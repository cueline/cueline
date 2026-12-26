using Cueline.Artifacts;

namespace Cueline.Render.Speech;

/// <summary>
/// The speech engines built into Cueline, with nothing to install and no script to write: the services it
/// calls over HTTPS — <c>azure</c>, <c>elevenlabs</c>, <c>google</c> and <c>openai</c> — <c>windows</c>,
/// the voices installed in Windows, and <c>cueline-voice</c>, the program on this computer.
/// <para>
/// <b>A project's own engine wins.</b> An entry called <c>azure</c> in <c>"engines"</c> is run as the
/// program it names. Only a name the project did not define is taken to mean the built-in service.
/// </para>
/// </summary>
internal static class CloudEngines
{
    /// <summary>Azure AI Speech.</summary>
    public const string Azure = "azure";

    /// <summary>ElevenLabs.</summary>
    public const string ElevenLabs = "elevenlabs";

    /// <summary>Google Cloud Text-to-Speech.</summary>
    public const string Google = "google";

    /// <summary>OpenAI's text to speech.</summary>
    public const string OpenAi = "openai";

    /// <summary>What a person choosing or using an OpenAI voice is told.</summary>
    public const string OpenAiNotice =
        "OpenAI shuts down the text-to-speech models Cueline uses (gpt-4o-mini-tts by default, tts-1, tts-1-hd) " +
        "on 6 January 2027 — choose another voice for films you will re-render after that date.";

    /// <summary>The voices installed in Windows: offline, no key.</summary>
    public const string Windows = "windows";

    /// <summary>Cueline Voice, the program on this computer: offline, no key, started by the person.</summary>
    public const string CuelineVoice = "cueline-voice";

    /// <summary>Every built-in service, by the name a voice uses for it.</summary>
    public static IReadOnlyList<string> Names { get; } = [Azure, ElevenLabs, Google, OpenAi, Windows, CuelineVoice];

    /// <summary>Whether <paramref name="engine"/> names a built-in service.</summary>
    public static bool IsBuiltIn(string engine) => Names.Contains(engine, StringComparer.Ordinal);

    /// <summary>Whether <paramref name="engine"/> is a built-in service for this project: one it did not define itself.</summary>
    public static bool IsBuiltIn(string engine, RenderConfig config) => IsBuiltIn(engine) && !config.Engines.ContainsKey(engine);

    /// <inheritdoc cref="IsBuiltIn(string, RenderConfig)"/>
    public static bool IsBuiltIn(string engine, ProjectConfig config) => IsBuiltIn(engine) && !config.Engines.ContainsKey(engine);

    /// <summary>
    /// How every engine of a project is made: its own programs first, then the built-in services.
    /// Making one asks for no key — that happens only when a sentence has to be said, so a film
    /// whose every clip is cached renders on a machine with no keys at all.
    /// </summary>
    public static Func<string, ISpeechEngine> For(RenderConfig config, HttpClient? http = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        var secrets = new SpeechSecrets(config.SecretsId);
        var made = new Dictionary<string, ISpeechEngine>(StringComparer.Ordinal);

        return engine =>
        {
            if (made.TryGetValue(engine, out var known))
                return known;

            ISpeechEngine created = IsBuiltIn(engine, config)
                ? Create(engine, secrets, http, engine == ElevenLabs ? Dictionaries(config, http) : null, config.CacheDirectory)
                : new ProcessEngine(config.EngineFor(engine));

            made[engine] = created;

            return created;
        };
    }

    /// <summary>
    /// The lexicon as an ElevenLabs pronunciation dictionary, when the project keeps one: it has a
    /// lexicon, a cache to remember the dictionary in, and has not turned it off.
    /// </summary>
    internal static ElevenLabsDictionaries? Dictionaries(RenderConfig config, HttpClient? http)
        => config.ElevenLabsDictionary && !config.Lexicon.IsEmpty && config.CacheFolder is { } cache
            ? new ElevenLabsDictionaries(config.Lexicon, config.ProjectName ?? "project", cache, http)
            : null;

    /// <summary>A built-in service; ElevenLabs with the project's lexicon as <paramref name="dictionaries"/>, when given.</summary>
    public static ISpeechEngine Create(string engine, SpeechSecrets secrets, HttpClient? http = null, ElevenLabsDictionaries? dictionaries = null,
        string? cacheDirectory = null)
        => engine switch
        {
            Azure => new AzureSpeechEngine(secrets, http),
            ElevenLabs => new ElevenLabsEngine(secrets, http, dictionaries: dictionaries),
            Google => new GoogleSpeechEngine(secrets, http),
            OpenAi => new OpenAiSpeechEngine(secrets, http),
            Windows => new WindowsSpeechEngine(),
            CuelineVoice => new CuelineVoiceEngine(http, cacheFolder: cacheDirectory),
            _ => throw new RenderException($"'{engine}' is not a built-in speech service. They are: {string.Join(", ", Names)}."),
        };

    /// <summary>
    /// What a built-in service would say is missing before it could speak — the message naming the
    /// key and where it goes — or <c>null</c> when everything it needs is there. Nothing is sent.
    /// </summary>
    public static string? MissingCredential(string engine, SpeechSecrets secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);

        return engine switch
        {
            Azure => AzureProblem(secrets),
            ElevenLabs => secrets.Find(Secret.ElevenLabsKey) is null ? secrets.Missing(Secret.ElevenLabsKey, "<api-key>") : null,
            Google => secrets.Find(Secret.GoogleKey) is null && secrets.Find(Secret.GoogleCredentials) is null
                ? secrets.Missing(Secret.GoogleKey, "<api-key>")
                : null,
            OpenAi => secrets.Find(Secret.OpenAiKey) is null ? secrets.Missing(Secret.OpenAiKey, "<api-key>") : null,
            _ => null,
        };
    }

    private static string? AzureProblem(SpeechSecrets secrets)
    {
        try
        {
            return AzureSpeechEngine.RegionProblem(secrets.RequirePair(Secret.AzureKey, Secret.AzureRegion, "<key>", "westeurope").Second);
        }
        catch (RenderException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>
    /// What can list an engine's voices: the service itself for a built-in one, Piper's published index
    /// for <c>piper</c>, and nothing for a program the project defined — Cueline cannot know what it says.
    /// </summary>
    public static IVoiceCatalog? CatalogFor(string engine, RenderConfig config, HttpClient? http = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (engine == "piper")
            return new PiperVoices(http);

        return IsBuiltIn(engine, config)
            ? (IVoiceCatalog)Create(engine, new SpeechSecrets(config.SecretsId), http)
            : null;
    }

    /// <summary>
    /// Checks what a voice for a built-in service says beyond its name, when the configuration is read —
    /// not halfway through a render, after the first paid sentences. <paramref name="section"/> is where
    /// it was found: <c>"voices"</c>, or a role's entry in <c>"cast"</c> such as <c>"cast.client"</c>.
    /// </summary>
    public static void Check(VoiceChoice voice, Language language, string section = "voices")
    {
        ArgumentNullException.ThrowIfNull(voice);

        var at = $"\"{section}.{language}\"";

        if (voice.Rate is { } rate)
        {
            if (!SpeechRate.TryMultiplier(rate, out var multiplier))
                throw new ProjectConfigException(
                    $"{at}.rate in cueline.json is '{rate}'. Write it as a percentage — \"-8%\", \"+10%\" — or as a " +
                    "multiplier such as \"0.92\".");

            var (low, high) = RateRange(voice.Engine);

            if (multiplier < low || multiplier > high)
                throw new ProjectConfigException(
                    $"{at}.rate in cueline.json is '{rate}', and {voice.Engine} reads only between {Percent(low)} and " +
                    $"{Percent(high)} of a voice's own pace.");
        }

        // OpenAI takes a style as words in its instructions ("warm", "calm"), and one of its models.
        if (voice.Style is not null && voice.Engine is not (Azure or OpenAi))
            throw new ProjectConfigException(
                $"{at}.style in cueline.json is understood only by \"azure\" and \"openai\" voices; {voice.Engine} has no styles.");

        if (voice.Model is not null && voice.Engine is not (ElevenLabs or OpenAi))
            throw new ProjectConfigException(
                $"{at}.model in cueline.json is understood only by \"elevenlabs\" and \"openai\" voices; {voice.Engine} has no models to choose.");
    }

    /// <summary>How much slower or faster than its own pace a service reads, as multipliers.</summary>
    public static (double Low, double High) RateRange(string engine)
        => engine switch
        {
            ElevenLabs => (0.7, 1.2),
            Google or OpenAi => (0.25, 4.0),
            CuelineVoice => (0.7, 1.3),
            _ => (0.5, 2.0),
        };

    private static string Percent(double multiplier) => $"{multiplier * 100:0}%";
}

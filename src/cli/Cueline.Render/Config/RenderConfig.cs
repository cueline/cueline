namespace Cueline.Render;

/// <summary>
/// What a project says about how its films are made — the part of <c>cueline.json</c> the renderer
/// reads. Directing and camera settings belong to the recording side and never reach here.
/// </summary>
internal sealed record RenderConfig
{
    /// <summary>
    /// Which languages this project ships. A story saying something in a language absent from here
    /// stops the run: <c>"eng"</c> for <c>"en"</c> is a typo, and the alternative to stopping is
    /// quietly producing a film nobody asked for.
    /// </summary>
    public IReadOnlyList<Language> Languages { get; init; } = [Language.English];

    /// <summary>Who reads each language.</summary>
    public IReadOnlyDictionary<Language, VoiceChoice> Voices { get; init; } = new Dictionary<Language, VoiceChoice>
    {
        [Language.English] = new("piper", "en_US-ljspeech-high"),
    };

    /// <summary>
    /// How to run each speech engine. Piper is defined out of the box and deliberately so: the first
    /// film anyone makes has to work with no account, no card and no network.
    /// </summary>
    public IReadOnlyDictionary<string, EngineConfig> Engines { get; init; } = new Dictionary<string, EngineConfig>
    {
        ["piper"] = new(
            Command: "piper",
            Args: ["--model", "{voice}", "--output_file", "{out}"],
            Extension: "wav"),
    };

    /// <summary>
    /// How to say things that are written differently from how they sound — usually the product's
    /// own name. See <see cref="Pronunciation"/>.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Pronounce { get; init; }
        = new Dictionary<string, IReadOnlyDictionary<string, string>>();

    /// <summary>
    /// Words written one way and said another, found in every cue without marking them. See
    /// <see cref="Spoken.Lexicon"/>.
    /// </summary>
    public Spoken.Lexicon Lexicon { get; init; } = Spoken.Lexicon.Empty;

    /// <summary>
    /// Voices beyond the one per language: a role, then who reads it in each language. A paragraph
    /// with <c>[[voice:role]]</c> is read by it.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<Language, VoiceChoice>> Cast { get; init; }
        = new Dictionary<string, IReadOnlyDictionary<Language, VoiceChoice>>();

    /// <summary>Whether to ask engines that can tell when each word is said.</summary>
    public bool WordTimings { get; init; }

    /// <summary>
    /// Whether subtitles follow the narrator word by word — which needs to know when every word is
    /// said, estimated where the engine could not tell.
    /// </summary>
    public bool WordByWordSubtitles { get; init; }

    /// <summary>
    /// Whether the built-in ElevenLabs engine keeps the lexicon as a pronunciation dictionary on the
    /// account and attaches it to its requests. See <see cref="Speech.ElevenLabsDictionaries"/>. Off
    /// in a configuration built by hand; on for a project unless <c>cueline.json</c> turns it off.
    /// </summary>
    public bool ElevenLabsDictionary { get; init; }

    /// <summary>The project's name — its folder — as service-side resources such as dictionaries are named.</summary>
    public string? ProjectName { get; init; }

    /// <summary>The project's cache folder, where small records of what was sent to a service are kept; <c>null</c> for none.</summary>
    public string? CacheFolder { get; init; }

    /// <summary>
    /// The breath between paragraphs, in milliseconds. A paragraph break is a pause for the
    /// narrator, so it lengthens the step — and the recorder has to know by how much, or the
    /// picture moves on while the narrator is still between sentences.
    /// </summary>
    public int ParagraphPauseMs { get; init; } = 400;

    /// <summary>
    /// Where spoken clips are kept between runs: <c>.cueline/cache/speech</c> in the project unless
    /// <c>cacheDirectory</c> says otherwise. Point that somewhere the whole team sees and nobody pays
    /// twice for a sentence that has already been said. <c>null</c> only when built by hand, and then
    /// the narrator has to be given a cache.
    /// </summary>
    public string? CacheDirectory { get; init; }

    /// <summary>
    /// Where files that live for one command are made — <c>.cueline/cache/tmp</c> in a project — or
    /// <c>null</c> for the system's temporary folder.
    /// </summary>
    public string? TemporaryDirectory { get; init; }

    /// <summary>
    /// A <c>dotnet user-secrets</c> store to look in for speech keys before the one called
    /// <c>cueline</c>. See <see cref="Speech.SpeechSecrets"/>.
    /// </summary>
    public string? SecretsId { get; init; }

    /// <summary>Looks up who reads a language, or says plainly that nobody does.</summary>
    public VoiceChoice VoiceFor(Language language)
        => Voices.TryGetValue(language, out var voice)
            ? voice
            : throw new RenderException(
                $"No voice is set for '{language}'. Add it to \"voices\" in the project configuration.");

    /// <summary>
    /// Who reads a paragraph: the language's own voice, or the voice <paramref name="role"/> has in
    /// <c>"cast"</c> — refused plainly when the role or its language is missing, rather than read by
    /// the wrong person.
    /// </summary>
    public VoiceChoice VoiceFor(Language language, string? role)
    {
        if (role is null)
            return VoiceFor(language);

        if (!Cast.TryGetValue(role, out var voices))
            throw new RenderException(
                $"[[voice:{role}]] names a role that is not in \"cast\" in cueline.json. " +
                (Cast.Count == 0 ? "There is no cast yet." : $"The cast is: {string.Join(", ", Cast.Keys.Order(StringComparer.Ordinal))}."));

        return voices.TryGetValue(language, out var voice)
            ? voice
            : throw new RenderException($"\"cast.{role}\" in cueline.json has no voice for '{language}'.");
    }

    /// <summary>Looks up how to run an engine, or says plainly that it is not defined.</summary>
    public EngineConfig EngineFor(string engine)
        => Engines.TryGetValue(engine, out var found)
            ? found
            : throw new RenderException(
                $"No engine called '{engine}' is defined. Known engines: " +
                $"{string.Join(", ", Engines.Keys.Union(Speech.CloudEngines.Names).Order(StringComparer.Ordinal))}.");
}

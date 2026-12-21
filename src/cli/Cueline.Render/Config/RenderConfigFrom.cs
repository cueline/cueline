using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>Turns a project's configuration into the part the renderer reads.</summary>
internal static class RenderConfigFrom
{
    /// <summary>
    /// Maps a project's file onto renderer settings.
    /// <para>
    /// Paths are resolved against the project, never against wherever the command happened to be
    /// typed. Left to the working directory, running the same command from one folder up would
    /// silently miss the cache and pay to say everything a second time.
    /// </para>
    /// </summary>
    public static RenderConfig ForRendering(this ProjectConfig config, string root)
    {
        ArgumentNullException.ThrowIfNull(config);

        var paths = ProjectPaths.For(root, config);
        var engines = Engines(config, paths);

        return new RenderConfig
        {
            Languages = [.. config.Languages.Select(Language.Parse)],
            Voices = Voices(config, config.Voices, "voices"),
            Engines = engines,
            Pronounce = config.Pronounce.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, string>)p.Value),
            Lexicon = new Spoken.Lexicon(LexiconFiles.Merge(config, root).ToDictionary(
                l => l.Key, l => (IReadOnlyDictionary<string, LexiconEntry>)(l.Value ?? []), StringComparer.Ordinal)),
            Cast = config.Cast.ToDictionary(
                c => c.Key,
                c => (IReadOnlyDictionary<Language, VoiceChoice>)Voices(config, c.Value ?? [], $"cast.{c.Key}"),
                StringComparer.Ordinal),
            WordTimings = config.WordTimings,
            WordByWordSubtitles = config.Subtitles?.WordByWord ?? false,
            ElevenLabsDictionary = config.ElevenLabs?.Dictionary ?? true,
            ProjectName = Path.GetFileName(Path.TrimEndingDirectorySeparator(paths.Root)),
            CacheFolder = paths.Cache,
            ParagraphPauseMs = config.ParagraphPauseMs,
            CacheDirectory = paths.Speech,
            TemporaryDirectory = paths.Temporary,
            SecretsId = string.IsNullOrWhiteSpace(config.SecretsId) ? null : config.SecretsId.Trim(),
        };
    }

    /// <summary>
    /// Who reads each language, with the settings only the built-in services understand checked
    /// against the engine they were written for.
    /// <para>
    /// A <c>"rate"</c> on a voice read by a program would be dropped without a word, and the narrator
    /// would come out at the old pace with nothing to say why. Refused instead, with the setting named.
    /// </para>
    /// </summary>
    private static Dictionary<Language, VoiceChoice> Voices(
        ProjectConfig config, Dictionary<string, VoiceEntry> entries, string at)
    {
        var voices = new Dictionary<Language, VoiceChoice>();

        foreach (var (language, entry) in entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Engine) || string.IsNullOrWhiteSpace(entry.Voice))
                throw new ProjectConfigException(
                    $"\"{at}.{language}\" in cueline.json needs both \"engine\" and \"voice\" — for example " +
                    "{ \"engine\": \"piper\", \"voice\": \"en_US-ljspeech-high\" }.");

            var choice = new VoiceChoice(entry.Engine.Trim(), entry.Voice.Trim())
            {
                Rate = Blank(entry.Rate),
                Style = Blank(entry.Style),
                Model = Blank(entry.Model),
                CacheAs = Blank(entry.CacheAs),
            };

            var cloud = Speech.CloudEngines.IsBuiltIn(choice.Engine, config);

            if (!cloud && choice.HasSettings)
                throw new ProjectConfigException(
                    $"\"{at}.{language}\" in cueline.json sets {Named(choice)}, which only the built-in " +
                    $"engines {string.Join(", ", Speech.CloudEngines.Names)} understand. '{choice.Engine}' " +
                    "would ignore it; remove it, or pass it in the engine's own \"args\".");

            // The keys were made canonical as cueline.json was read (ConfigLanguages), so this only
            // states what they already are.
            var spoken = Language.Parse(language);

            if (cloud)
                Speech.CloudEngines.Check(choice, spoken, at);

            voices[spoken] = choice;
        }

        return voices;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Named(VoiceChoice choice)
        => string.Join(" and ", new[]
        {
            choice.Rate is null ? null : "\"rate\"",
            choice.Style is null ? null : "\"style\"",
            choice.Model is null ? null : "\"model\"",
        }.OfType<string>());

    /// <summary>
    /// The engines a project can use: the built-in ones, with anything the project says taking
    /// precedence — each started in the project, with <c>{scripts}</c>, <c>{assets}</c>,
    /// <c>{cache}</c> and <c>{root}</c> in its command and arguments replaced by those folders.
    /// <para>
    /// <b>Redefining a built-in engine is the point, not an edge case.</b> A project pointing piper
    /// at its own copy, or adding the arguments a particular build needs, is the ordinary way to use
    /// this — and until it was tried on a machine that needed it, doing so crashed with nothing but
    /// "an item with the same key has already been added".
    /// </para>
    /// <para>
    /// <b>Started in the project</b>, so <c>"-File", ".cueline/scripts/Invoke-AzureTts.ps1"</c> means
    /// the same script whichever folder <c>cueline</c> was typed in. A command named by a relative
    /// path (<c>tools/piper/piper.exe</c>) is resolved against the project too; a bare name is still
    /// looked up on the PATH, and an absolute path is used as it is.
    /// </para>
    /// </summary>
    private static Dictionary<string, EngineConfig> Engines(
        ProjectConfig config, ProjectPaths paths)
    {
        var engines = new Dictionary<string, EngineConfig>(StringComparer.Ordinal);

        foreach (var (name, engine) in Defaults)
            engines[name] = engine with { WorkingDirectory = paths.Root };

        foreach (var (name, engine) in config.Engines)
        {
            if (engine is null || string.IsNullOrWhiteSpace(engine.Command))
                throw new ProjectConfigException(
                    $"\"engines.{name}.command\" is missing in cueline.json. Name the program that speaks — " +
                    "\"piper\", \"powershell\", or a path relative to the project.");

            if (string.IsNullOrWhiteSpace(engine.Extension))
                throw new ProjectConfigException(
                    $"\"engines.{name}.extension\" is missing in cueline.json. Say what the engine writes, " +
                    "without the dot: \"wav\" or \"mp3\".");

            engines[name] = new EngineConfig(
                Command(paths.Expand(engine.Command), paths.Root),
                [.. (engine.Args ?? []).Select(paths.Expand)],
                engine.Extension)
            {
                WorkingDirectory = paths.Root,
            };
        }

        if (engines.TryGetValue(PiperEngine, out var piper) && piper.Command == PiperEngine)
            engines[PiperEngine] = piper with { FindsInstalledPiper = true };

        return engines;
    }

    /// <summary>A command named by a relative path, resolved against the project; anything else as it is.</summary>
    private static string Command(string command, string root)
        => !Path.IsPathRooted(command) && command.IndexOfAny(['/', '\\']) >= 0
            ? Path.GetFullPath(command, root)
            : command;

    /// <summary>The built-in engine's name, and the program it starts.</summary>
    private const string PiperEngine = "piper";

    /// <summary>
    /// What a project gets without writing anything. Piper, because the first film anyone makes has
    /// to work with no account, no card and no network.
    /// </summary>
    private static readonly Dictionary<string, EngineConfig> Defaults = new(StringComparer.Ordinal)
    {
        [PiperEngine] = new(PiperEngine, ["--model", "{voice}", "--output_file", "{out}"], "wav"),
    };
}

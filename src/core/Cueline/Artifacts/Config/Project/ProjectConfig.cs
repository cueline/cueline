using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>
/// A project's <c>cueline.json</c>: everything that is true of every film it makes.
/// <para>
/// It lives here, with the file shapes, because both halves of a run read it. The picture's size in
/// particular has to be one number in one place: the recording is captured at it and the film is cut
/// to it, and two copies drifting apart shows up as black bars down the sides of every film.
/// </para>
/// <para>
/// Settings live here rather than in code because that is what they are — decisions about the
/// product, not about one story. Speeding the typing up by a quarter after watching a film should
/// be one line in one file, not an edit to a library.
/// </para>
/// </summary>
internal sealed record ProjectConfig
{
    /// <summary>Name this file always has, in the root of a project.</summary>
    public const string FileName = "cueline.json";

    /// <summary>Which languages this project ships.</summary>
    public string[] Languages { get; init; } = ["en"];

    /// <summary>Who reads each language.</summary>
    public Dictionary<string, VoiceEntry> Voices { get; init; } = [];

    /// <summary>
    /// How to run each speech engine that is a program on the machine. Piper is defined out of the
    /// box; <c>azure</c>, <c>elevenlabs</c> and <c>google</c> are built in and need no entry here.
    /// </summary>
    public Dictionary<string, EngineEntry> Engines { get; init; } = [];

    /// <summary>
    /// The name of a <c>dotnet user-secrets</c> store that holds speech keys, read before the store
    /// called <c>cueline</c> that is always read. Only needed to reuse a store that already exists —
    /// an application's <c>UserSecretsId</c>, say. Keys themselves never go in this file.
    /// </summary>
    public string? SecretsId { get; init; }

    /// <summary>How to say what is written differently from how it sounds.</summary>
    public Dictionary<string, Dictionary<string, string>> Pronounce { get; init; } = [];

    /// <summary>
    /// How the narrator says words the story writes as they appear on screen, per language: the
    /// written form, then how it sounds — <c>"Zorbic": "Zorbik"</c>, or a whole entry with
    /// <c>say</c>, <c>ipa</c>, <c>spell</c>, <c>lang</c> and <c>forms</c>. Found in every cue
    /// without any marking, inflected forms included; subtitles and the guide keep the written form.
    /// </summary>
    public Dictionary<string, Dictionary<string, LexiconEntry>> Lexicon { get; init; } = [];

    /// <summary>
    /// Pronunciation dictionaries kept outside the project, so one file can serve many of them: each
    /// has the shape of <see cref="Lexicon"/>. A leading <c>~/</c> is the user's profile folder,
    /// environment variables are expanded, and a relative path starts at the project. A later file
    /// overrides an earlier one, and <see cref="Lexicon"/> overrides them all. See <see cref="LexiconFiles"/>.
    /// </summary>
    public string[] LexiconFiles { get; init; } = [];

    /// <summary>
    /// More voices than one per language: a role, then who reads it in each language. A paragraph
    /// that starts with <c>[[voice:role]]</c> is read by that voice — a dialogue, or a second
    /// narrator for the summary.
    /// </summary>
    public Dictionary<string, Dictionary<string, VoiceEntry>> Cast { get; init; } = [];

    /// <summary>What only the built-in ElevenLabs engine reads. See <see cref="ElevenLabsEntry"/>.</summary>
    [JsonPropertyName("elevenlabs")]
    public ElevenLabsEntry ElevenLabs { get; init; } = new();

    /// <summary>
    /// Whether to ask the speech service when each word is said, where it can tell — kept beside
    /// every clip and written into <c>voice.json</c>. Off unless turned on.
    /// </summary>
    public bool WordTimings { get; init; }

    /// <summary>The breath between paragraphs, in milliseconds.</summary>
    public int ParagraphPauseMs { get; init; } = 400;

    /// <summary>
    /// Whether a film says its narration is AI-generated, in its MP4 tags and its description. The
    /// creator's choice; left out, it is marked, since disclosure can be a legal duty.
    /// </summary>
    public bool? MarkAiNarration { get; init; }

    /// <summary>
    /// Where spoken clips are kept, relative to the project. Share it and nobody pays twice for a
    /// sentence. Left out, they are kept in <c>speech</c> under <see cref="PathsEntry.Cache"/>.
    /// </summary>
    public string? CacheDirectory { get; init; }

    /// <summary>
    /// Where Cueline keeps what it reads and what it writes: films, its working files, the pictures
    /// and pages stories use, and the scripts engines run. See <see cref="ProjectPaths"/>.
    /// </summary>
    public PathsEntry Paths { get; init; } = new();

    /// <summary>How long what is cached is kept.</summary>
    public CacheEntry Cache { get; init; } = new();

    /// <summary>Where the story begins, when a story does not say otherwise.</summary>
    public string? Url { get; init; }

    /// <summary>The size of the picture, and therefore of the film.</summary>
    public CaptureEntry Capture { get; init; } = new();

    /// <summary>How the finished film is dressed: what is on it that the application never drew.</summary>
    public LookEntry Look { get; init; } = new();

    /// <summary>How the finished film is encoded.</summary>
    public EncodingEntry Encoding { get; init; } = new();

    /// <summary>The written guide made beside every film. See <see cref="GuideEntry"/>.</summary>
    public GuideEntry Guide { get; init; } = new();

    /// <summary>The subtitles written beside every film. See <see cref="SubtitlesEntry"/>.</summary>
    public SubtitlesEntry Subtitles { get; init; } = new();

    /// <summary>How a Windows desktop application is recorded. See <see cref="DesktopEntry"/>.</summary>
    public DesktopEntry Desktop { get; init; } = new();

    /// <summary>
    /// Where the picture is recorded: <c>"none"</c> (the default) on this desktop, as always;
    /// <c>"sandbox"</c> inside Windows Sandbox, as <c>cueline render --isolated</c> does, so nothing of
    /// the person's own work can come into the frame and their mouse stays theirs.
    /// </summary>
    public string Isolation { get; init; } = SandboxEntry.IsolationNone;

    /// <summary>How the recording runs inside Windows Sandbox. See <see cref="SandboxEntry"/>.</summary>
    public SandboxEntry Sandbox { get; init; } = new();

    /// <summary>
    /// How <c>cueline render</c> plays a story written in any language: the command that runs the
    /// project's tests. See <see cref="TestEntry"/>.
    /// </summary>
    public TestEntry Test { get; init; } = new();

    /// <summary>
    /// Lines of films a project makes from one set of stories: a name, then what differs for the films
    /// of that line — any key of this file — plus <c>"default": true</c> on the line a story without
    /// <c>[CuelineStory(Line = ...)]</c> belongs to. Empty, as it is unless written: one line, this
    /// file as it stands. Kept as written; <see cref="ConfigLayers"/> lays a line over the rest.
    /// </summary>
    public Dictionary<string, JsonObject> Lines { get; init; } = [];

    /// <summary>
    /// Other cuts of the same recording: a name, then what differs — only what the cut reads (the
    /// cards, the watermark, the agenda, the poster, the music, the encoding, where the film goes).
    /// <c>cueline render --variant &lt;name&gt;</c> cuts one. Kept as written; see <see cref="ConfigLayers"/>.
    /// </summary>
    public Dictionary<string, JsonObject> Variants { get; init; } = [];

    /// <summary>
    /// Whatever the project wants to keep beside its settings — passed through exactly as written by
    /// <c>cueline describe</c>, and never read by Cueline. <c>null</c> when there is none.
    /// </summary>
    public JsonObject? Project { get; init; }

    /// <summary>What a machine has to have before it makes this project's films. See <see cref="RequiresEntry"/>.</summary>
    public RequiresEntry Requires { get; init; } = new();

    /// <summary>The project's name, logo, colours and fonts. See <see cref="BrandEntry"/>.</summary>
    public BrandEntry Brand { get; init; } = new();

    /// <summary>The page that lists every film, made by <c>cueline index</c>. See <see cref="IndexEntry"/>.</summary>
    public IndexEntry Index { get; init; } = new();

    /// <summary>
    /// What a story may say about itself with <c>[CuelineMeta]</c>: a name, then whether it has to,
    /// what it is when it does not, and what values it takes. Empty: anything goes.
    /// </summary>
    public Dictionary<string, MetaEntry> Meta { get; init; } = [];

    /// <summary>
    /// Reads the file, or hands back defaults when a project has not written one yet. Every language
    /// in it comes back in its canonical form (<see cref="LanguageCode"/>).
    /// </summary>
    /// <exception cref="ProjectConfigException">The file is not valid JSON, or names a language that is not a language code.</exception>
    public static ProjectConfig Load(string directory)
    {
        var path = Path.Combine(directory, FileName);

        if (!File.Exists(path))
            return new ProjectConfig();

        try
        {
            return ConfigLanguages.Canonical(JsonSerializer.Deserialize<ProjectConfig>(File.ReadAllText(path), Reading)
                ?? new ProjectConfig());
        }
        catch (JsonException ex)
        {
            throw new ProjectConfigException($"'{path}' is not valid JSON: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Reads the file as one story's film sees it: the line it belongs to laid over the file, then the
    /// story's own <c>[CuelineSetting]</c>s, then the variant being cut. See <see cref="ConfigLayers"/>.
    /// With nothing to lay over the file, exactly what <see cref="Load"/> reads.
    /// </summary>
    /// <param name="directory">The project: the folder <c>cueline.json</c> is in.</param>
    /// <param name="scope">The line, settings and variant; <see cref="ConfigScope.None"/> for the file as it stands.</param>
    /// <exception cref="ProjectConfigException">An unknown line or variant, or a key a layer may not change.</exception>
    public static ProjectConfig LoadFor(string directory, ConfigScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        var path = Path.Combine(directory, FileName);
        var file = ConfigLayers.Read(path);
        var layered = ConfigLayers.Layer(file ?? ConfigLayers.NewObject(), scope);

        if (layered is null)
            return Load(directory);

        try
        {
            return ConfigLanguages.Canonical(layered.Deserialize<ProjectConfig>(Reading) ?? new ProjectConfig());
        }
        catch (JsonException ex)
        {
            throw new ProjectConfigException(
                $"'{path}', with {scope.Describe()} laid over it, does not read as settings: {ex.Message}", ex);
        }
    }

    internal static readonly JsonSerializerOptions Reading = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,

        // Here and not on the type: a lexicon entry is written as a string or as an object, and the
        // schema test reads the type's own shape — the object — through a contract of its own.
        Converters = { new LexiconEntryConverter() },
    };
}

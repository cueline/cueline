using System.ComponentModel;
using System.Text;
using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Cli.Documents;
using Cueline.Render;
using Cueline.Render.Speech;

using Cueline.Render.Scan;

using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Cueline.Cli.Mcp;

/// <summary>
/// The tools a server started with <c>--beginner</c> adds, for a person who does not program: make
/// the project, dress the film, connect a voice and open the finished film.
/// <para>
/// Unlike <see cref="CuelineTools"/>, these write files — the project's own scaffolding, the keys of
/// <c>cueline.json</c> they are given, the key store and the shared lexicon — because the person on the
/// other side has nobody to review a change and no way to make it by hand. They write nothing else: no
/// story, no page object, nothing outside the project and the folder the server started in but the key
/// store and a shared lexicon that does not exist yet.
/// </para>
/// </summary>
internal sealed class BeginnerTools(ProjectHolder holder, ChildLauncher cueline, KeyWindow.Opener open)
{
    /// <summary>The name of the folder in the person's Documents a project is made in when the agent names none.</summary>
    internal const string DefaultFolder = "Cueline";

    /// <summary>
    /// Where the shared lexicon is kept when the agent names no file: in the person's profile, outside
    /// every project, the place the documentation uses for it.
    /// </summary>
    internal const string DefaultSharedLexicon = "~/.cueline/lexicon.json";

    /// <summary>How long connect_voice waits for the person when the agent does not say.</summary>
    internal const int DefaultWaitSeconds = 600;

    private static readonly string[] HighlightNames = ["dim", "outline", "none"];

    /// <summary>Where the keys are saved: the store every Cueline project on this computer reads.</summary>
    internal string Store { get; init; } = Path.Combine(SpeechSecrets.UserSecretsRoot, SpeechSecrets.DefaultStore, SpeechSecrets.FileName);

    /// <summary>The machine suggest_voice looks at.</summary>
    internal IMachine Machine { get; init; } = new RealMachine();

    [McpServerTool(Name = "suggest_voice", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "What can read a language on this computer: the default (the free piper voice), whether Cueline Voice " +
        "can be suggested (installed, or this machine can run it), every other option with why it is or is not " +
        "available, and what to check before publishing. Call it before create_project or setup_film chooses " +
        "a voice; the person decides. Changes nothing.")]
    public Task<VoiceAdvice> SuggestVoiceAsync(
        [Description("The language of the film, e.g. pl. Default: en.")] string language = "en")
        => VoiceAdvisor.AdviseAsync(Machine, Language.Parse(Languages(language)[0]));

    [McpServerTool(Name = "create_project", Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description(
        "Makes a new Cueline project, for a person who does not program: the test project (stories are C#), " +
        "cueline.json and a first story to start from. Before calling, ask the person, one question per reply: " +
        "what the film should show; where to keep the films (suggest the Cueline folder in their Documents); " +
        "the languages of the films (default: theirs); and who narrates (call suggest_voice: the free piper voice " +
        "is the default); and whether to mark in the film that its narration is AI-generated (default yes). " +
        "Films are always narrated unless the person asks for silence. One project " +
        "holds many films: a new film is a new story in the existing project, not a new project. Refused when " +
        "there already is a project. Next: setup_film for colours and voice, offer the person a shared lexicon " +
        "(shared_lexicon), doctor, then write the story and render it.")]
    public ProjectMade CreateProject(
        [Description("Leave out for the Cueline folder in the person's Documents. Elsewhere: a full path, or a folder below the folder the server was started in.")] string? folder = null,
        [Description("The web address of the application the film is about, e.g. https://shop.example.com. Leave out to set it later (\"url\" in cueline.json).")] string? address = null,
        [Description("The languages of the films, separated by commas, e.g. pl or pl, en. Default: en.")] string? languages = null,
        [Description("Who reads: piper (free, the default), azure, elevenlabs, google or openai (these need a key: connect_voice), or windows (free, the voices installed in Windows), or cueline-voice (free, the Cueline Voice program on this computer).")] string? engine = null,
        [Description("The person's answer to \"Mark in the film that its narration is AI-generated?\" (default yes). Leave out when nobody was asked or the film is silent.")] bool? markAiNarration = null)
    {
        if (holder.Current is { } existing)
            throw new McpException($"There already is a Cueline project in '{existing.Root}'. Use it; setup_film changes its settings.");

        if (folder is not null && folder.Replace('\\', '/').StartsWith("//", StringComparison.Ordinal))
            throw new McpException($"'{folder}' is a network path. Make the project in a folder on this computer.");

        var target = folder is null ? holder.Films
            : Path.IsPathFullyQualified(folder) ? Path.GetFullPath(folder)
            : Below(folder);
        var spoken = Languages(languages ?? "en");
        var reader = Engine(engine ?? "piper");
        var voices = spoken.ToDictionary(l => l, l => new VoiceEntry(reader, Voice(reader, l)), StringComparer.Ordinal);

        var options = new InitOptions
        {
            Start = InitOptions.CleanStart(address),
            Languages = spoken,
            Voices = voices,
            MarkAiNarration = markAiNarration,
        };

        using var said = new StringWriter();

        try
        {
            Directory.CreateDirectory(target);
            Init.Write(target, options, said);
        }
        catch (Exception ex) when (ex is CuelineException or RenderException or ProjectConfigException or IOException or UnauthorizedAccessException)
        {
            throw new McpException(ex.Message, ex);
        }

        var project = holder.Open(target);

        var cautions = string.Concat(voices.Values.Select(v => VoiceChoices.Caution(v.Engine, v.Voice)).OfType<string>().Distinct(StringComparer.Ordinal).Select(c => " Tell the person: " + c));

        return new ProjectMade(
            project.Root,
            spoken,
            reader,
            voices.ToDictionary(v => v.Key, v => v.Value.Voice, StringComparer.Ordinal),
            (reader is "piper" or CloudEngines.Windows or CloudEngines.CuelineVoice
                ? "Run doctor; it names what to install (the .NET SDK, the browser, 'cueline install piper' for the free piper voice)."
                : $"Call connect_voice with engine '{reader}' so the person can paste the key, then run doctor.") + cautions);
    }

    [McpServerTool(Name = "setup_film", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Changes how the project's films look and sound, in cueline.json, keeping everything else in it: the product's " +
        "name, its logo, colours, how a step's target is shown, background music, the languages and who reads them. " +
        "Give only what the person chose; what is left out stays as it is. Colours as #rrggbb. A logo or a music file " +
        "has to be inside the project: copy it there first.")]
    public FilmSetUp SetupFilm(
        [Description("The product's name, as the title card writes it.")] string? name = null,
        [Description("The logo, a picture inside the project, e.g. .cueline/assets/logo.png.")] string? logo = null,
        [Description("The colour that stands out: highlights, buttons, the click ring. #rrggbb.")] string? accent = null,
        [Description("The colour behind the title card and boards. #rrggbb.")] string? background = null,
        [Description("The colour of text on them. #rrggbb.")] string? text = null,
        [Description("How the thing a step touches is shown: dim (the rest darkens), outline (a frame) or none.")] string? highlight = null,
        [Description("A music file inside the project, played quietly under the narration.")] string? music = null,
        [Description("The languages, separated by commas, e.g. pl, en. Each gets the engine's suggested voice.")] string? languages = null,
        [Description("Who reads: piper, azure, elevenlabs, google, openai, windows or cueline-voice. With languages left out, it reads the languages the project has.")] string? engine = null)
    {
        var project = holder.Project;
        var file = Path.Combine(project.Root, ProjectConfig.FileName);
        var before = File.ReadAllText(file);
        var after = before;
        var changed = new List<string>();
        string? note = null;

        if (Brand(project, name, logo, accent, background, text) is { Count: > 0 } brand)
        {
            after = ConfigEdit.Merge(after, "brand", brand);
            changed.Add("brand");
        }

        if (Look(project, highlight, music) is { Count: > 0 } look)
        {
            after = ConfigEdit.Merge(after, "look", look);
            changed.Add("look");
        }

        if (languages is not null || engine is not null)
        {
            var (spoken, voices) = Voicing(project, languages, engine);

            after = ConfigEdit.Set(after, "languages", spoken);
            after = ConfigEdit.Set(after, "voices", voices);
            changed.Add("languages");
            changed.Add("voices");

            var cautions = voices.Select(v => VoiceChoices.Caution((string)v.Value!["engine"]!, (string)v.Value!["voice"]!))
                .OfType<string>().Distinct(StringComparer.Ordinal).ToList();

            note = cautions.Count > 0 ? string.Join(" ", cautions) : null;
        }

        if (changed.Count == 0)
            throw new McpException("Nothing to change: give at least one of name, logo, accent, background, text, highlight, music, languages or engine.");

        Save(file, before, after);

        return new FilmSetUp(file, changed, note);
    }

    [McpServerTool(Name = "shared_lexicon", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Links the project to the person's shared lexicon, and makes the file first when there is none. The shared " +
        "lexicon is one file, outside every project, with the words of the person's trade that every one of their apps " +
        "and films says: company and product names, abbreviations, words borrowed from another language. Each project " +
        "lists it in \"lexiconFiles\", so the narrator says those words the same way everywhere, and a project's own " +
        "\"lexicon\" still wins. Offer it right after create_project: explain it to the person in a sentence or two, in " +
        "their words, with an example from their trade, and ask; call this only after a yes. A file that already exists " +
        "is only linked, never changed. Returns the file: words go in it as { \"pl\": { \"Zorbic\": \"Zorbik\" } }.")]
    public SharedLexiconLinked SharedLexicon(
        [Description("The file, a .json. Default: ~/.cueline/lexicon.json (~/ is the person's profile folder). Give another only when the person already keeps one elsewhere.")] string? file = null)
    {
        var project = holder.Project;
        var written = (file ?? DefaultSharedLexicon).Trim();
        var full = SharedFile(written, project.Root);
        var created = !File.Exists(full);

        if (created)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, StarterLexicon(project.Config.Languages), new UTF8Encoding(false));
        }

        var config = Path.Combine(project.Root, ProjectConfig.FileName);
        var before = File.ReadAllText(config);
        var listed = ConfigEdit.Get(before, "lexiconFiles") as JsonArray ?? [];
        var linked = !listed.Any(l => l is JsonValue v && v.TryGetValue<string>(out var path) && Same(path, full, project.Root));

        if (linked)
        {
            listed.Add(written);
            // Read as a render reads it, so a file that is not a lexicon is found now, not in the next film.
            Save(config, before, ConfigEdit.Set(before, "lexiconFiles", listed), p => p.Config.ForRendering(p.Root));
        }

        return new SharedLexiconLinked(
            full,
            created,
            linked,
            "Add the words the person names to this file, under each language of the films, and keep only this project's " +
            "own words in \"lexicon\" of cueline.json. lexicon_check finds the words that will likely sound wrong.");
    }

    /// <summary>
    /// Writes <paramref name="after"/> to <c>cueline.json</c> and reads the project again; when it does not
    /// read back — or <paramref name="check"/> refuses it — the file is put back as it was, so the project
    /// keeps working.
    /// </summary>
    private void Save(string file, string before, string after, Action<McpProject>? check = null)
    {
        File.WriteAllText(file, after, new UTF8Encoding(false));

        try
        {
            holder.Reload();
            check?.Invoke(holder.Project);
        }
        catch (ProjectConfigException ex)
        {
            File.WriteAllText(file, before, new UTF8Encoding(false));
            holder.Reload();

            throw new McpException($"cueline.json was left as it was: the change did not read back. {ex.Message}", ex);
        }
    }

    /// <summary>The full path of the shared lexicon as cueline.json will list it; refused unless it is a .json file.</summary>
    private static string SharedFile(string written, string root)
    {
        if (!written.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || written.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            throw new McpException($"'{written}' is not a lexicon file. Give a .json file, e.g. {DefaultSharedLexicon}.");

        var full = LexiconFiles.Resolve(written, root);

        return Directory.Exists(full)
            ? throw new McpException($"'{full}' is a folder. Give a .json file, e.g. {DefaultSharedLexicon}.")
            : full;
    }

    /// <summary>Whether a path cueline.json lists already leads to the shared lexicon.</summary>
    private static bool Same(string listed, string full, string root)
        => !string.IsNullOrWhiteSpace(listed) && ProjectPaths.SamePlace(LexiconFiles.Resolve(listed, root), full);

    /// <summary>A new shared lexicon: what it is, and an empty list of words for each language of the project.</summary>
    private static string StarterLexicon(IEnumerable<string> languages)
    {
        var lexicon = new JsonObject
        {
            ["$comment"] = "The shared lexicon: words of your trade (company and product names, abbreviations, borrowed words) " +
                "said the same way in every Cueline project that lists this file in \"lexiconFiles\". A project's own " +
                "\"lexicon\" wins over it. Each word is \"Written\": \"what to say\", or { \"say\", \"ipa\", \"spell\", \"lang\", \"forms\" (a form: a string, or { \"say\", \"ipa\" }), \"matchCase\" }.",
        };

        foreach (var language in languages)
            lexicon[language] = new JsonObject();

        return lexicon.ToJsonString(new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }) + "\n";
    }

    /// <summary>The <c>"brand"</c> settings given: the name, the logo and the colours; empty when none is.</summary>
    private static JsonObject Brand(McpProject project, string? name, string? logo, string? accent, string? background, string? text)
    {
        var brand = new JsonObject();
        var colors = new JsonObject();

        if (name is not null)
            brand["name"] = Named(name, "name");

        if (logo is not null)
            brand["logo"] = Relative(project, logo, "logo");

        foreach (var (role, value) in new[] { ("accent", accent), ("background", background), ("text", text) })
        {
            if (value is not null)
                colors[role] = Colour(value, role);
        }

        if (colors.Count > 0)
            brand["colors"] = colors;

        return brand;
    }

    /// <summary>The <c>"look"</c> settings given: how a step's target is shown, and the music; empty when none is.</summary>
    private static JsonObject Look(McpProject project, string? highlight, string? music)
    {
        var look = new JsonObject();

        if (highlight is not null)
        {
            var shown = highlight.Trim().ToLowerInvariant();

            if (!HighlightNames.Contains(shown))
                throw new McpException($"'{highlight}' is not a way to show a step's target. Use dim, outline or none.");

            look["highlight"] = shown;
        }

        if (music is not null)
            look["music"] = new JsonObject { ["file"] = "{root}/" + Relative(project, music, "music") };

        return look;
    }

    /// <summary>
    /// The languages, and a voice of one engine for each: the languages given or the project's, the
    /// engine given or the project's first, Piper when it has none.
    /// </summary>
    private static (JsonArray Languages, JsonObject Voices) Voicing(McpProject project, string? languages, string? engine)
    {
        var spoken = languages is null ? project.Config.Languages : Languages(languages);
        var reader = Engine(engine ?? project.Config.Voices.Values.FirstOrDefault()?.Engine ?? "piper");
        var voices = new JsonObject();

        foreach (var language in spoken)
            voices[language] = new JsonObject { ["engine"] = reader, ["voice"] = Voice(reader, language) };

        return (new JsonArray([.. spoken.Select(l => (JsonNode)JsonValue.Create(l))]), voices);
    }

    [McpServerTool(Name = "connect_voice", Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(
        "Connects a cloud voice: opens a window on the person's computer where they paste the key (and, for azure, " +
        "the region), and saves it in the key store every Cueline project on this computer reads. The key never " +
        "passes through the chat: never ask for it there. Waits until the window is sent. Then checks the key by " +
        "listing the engine's voices, which costs nothing.")]
    public async Task<VoiceConnected> ConnectVoiceAsync(
        [Description("azure, elevenlabs, google or openai.")] string engine,
        [Description("How long to wait for the person, in seconds. Default 600.")] int waitSeconds = DefaultWaitSeconds,
        CancellationToken cancellationToken = default)
    {
        var reader = Engine(engine);

        var (title, help, fields) = reader switch
        {
            CloudEngines.Azure => ("Connect the Azure voice",
                (string[])["In the Azure portal, open your Speech resource.", "Open 'Keys and Endpoint'.", "Copy KEY 1 and the Location/Region, and paste them here."],
                (KeyWindow.Field[])[new(Secret.AzureKey.Name, "KEY 1", Hidden: true), new(Secret.AzureRegion.Name, "Location/Region", Hidden: false, "westeurope")]),
            CloudEngines.ElevenLabs => ("Connect the ElevenLabs voice",
                ["On elevenlabs.io, open your profile and then 'API Keys'.", "Make a key, copy it and paste it here."],
                [new(Secret.ElevenLabsKey.Name, "API key", Hidden: true)]),
            CloudEngines.Google => ("Connect the Google voice",
                ["In the Google Cloud console, turn on the Text-to-Speech API.", "Under 'APIs & Services', 'Credentials', make an API key, copy it and paste it here."],
                [new(Secret.GoogleKey.Name, "API key", Hidden: true)]),
            CloudEngines.OpenAi => ("Connect the OpenAI voice",
                ["On platform.openai.com, open 'API keys' (in the settings).", "Make a new secret key, copy it and paste it here.", "The account needs credit: speech is paid per use."],
                [new(Secret.OpenAiKey.Name, "API key", Hidden: true)]),
            _ => throw new McpException($"'{engine}' needs no key: it is free and runs on this computer."),
        };

        var saved = await KeyWindow.AskAsync(
            title, help, fields, Store, open,
            TimeSpan.FromSeconds(Math.Clamp(waitSeconds, 30, 3600)), cancellationToken);

        if (saved.Count == 0)
            return new VoiceConnected(reader, [], Store, "The window was not sent in time. Call connect_voice again when the person is ready.", null);

        CommandOutput? check = null;

        if (holder.Current is { } project)
        {
            var run = await ChildProcess.RunAsync(
                cueline, ["voices", "--engine", reader, "--lang", project.Config.Languages.FirstOrDefault() ?? "en"],
                project.Root, CuelineTools.Quick, null, cancellationToken);

            // Hidden before it is cut: a secret cut in half is no longer recognised.
            var said = SecretDetectors.Hide(run.Output.TrimEnd());

            check = new CommandOutput(run.ExitCode, run.TimedOut, said.Length > 4000 ? said[..4000] + "\n…" : said);
        }

        return new VoiceConnected(
            reader, saved, Store,
            (check is null ? "Saved. Make a project, then the voices tool lists this engine's voices."
                : check.ExitCode == 0 ? "Saved and checked: the engine answered with its voices."
                : "Saved, but the engine refused it: read 'check', and call connect_voice again if the key or region was wrong.")
                + (reader == CloudEngines.OpenAi ? $" Tell the person: {CloudEngines.OpenAiNotice}" : string.Empty),
            check);
    }

    [McpServerTool(Name = "film_from_document", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Makes a film from a Markdown document: '# ' is the film's title, each '## ' section a board whose list items " +
        "appear one by one, and the paragraphs under it are what the narrator says. Writes the board pages and a story " +
        "(Stories/<Name>.cs); made again from the document whenever it changes. The document is read in the project's " +
        "first language; '<name>.<lang>.md' beside it, with the same sections, adds that language. Returns the plan: " +
        "show it to the person (boards and what is said) before rendering. Ask the person first, in one sentence, what " +
        "the film is about, and pass it as description: it is written beside the film for wherever it is published. " +
        "A section with a line " +
        "'<!-- scene: file.html -->' shows that page (in the assets folder) instead of its board: that is how a board " +
        "is made richer, with the make_scene prompt.")]
    public DocumentMade FilmFromDocument(
        [Description("The document, a .md file inside the folder the server was started in, e.g. strategy.md.")] string document,
        [Description("The film's slug (small letters, digits, hyphens). Leave out to take it from the title.")] string? slug = null,
        [Description("What the film is about, in one sentence of plain text (no links, no hashtags), in the document's language. Ask the person.")] string? description = null)
    {
        var project = holder.Project;
        var file = Document(document);

        try
        {
            return DocumentStory.Make(project.Root, project.Config, project.Paths, file, slug, description);
        }
        catch (CuelineException ex)
        {
            throw new McpException(ex.Message, ex);
        }
    }

    [McpServerTool(Name = "open_film", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Finds the newest finished film of the project (of one story and language when they are given) and opens a copy " +
        "of it in the computer's video player, so the person sees it and the next render can still replace the film. " +
        "Returns where the film is.")]
    public FilmFound OpenFilm(
        [Description("The story's slug, as list_stories gives it. Leave out for the newest film of any story.")] string? slug = null,
        [Description("The language, e.g. pl. Leave out for any.")] string? language = null,
        [Description("Open it for the person. Default true.")] bool show = true)
    {
        var project = holder.Project;
        var films = project.Paths.Films;

        var film = (Directory.Exists(films) ? Directory.EnumerateFiles(films, "*.mp4", SearchOption.AllDirectories) : [])
            .Where(f => slug is null || Path.GetFileName(f).Contains(slug, StringComparison.OrdinalIgnoreCase))
            .Where(f => language is null || Path.GetFileNameWithoutExtension(f).EndsWith("-" + language, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault()
            ?? throw new McpException(
                $"There is no finished film{(slug is null ? string.Empty : $" of '{slug}'")} in '{films}' yet. Render the story without framesOnly first.");

        if (show)
            open(Viewing(project, film));

        return new FilmFound(film, show);
    }

    /// <summary>
    /// A copy of the film for the player, in the cache. A player keeps the file it plays open, and on
    /// Windows the next render could then not replace the film: the person would have to close the
    /// player before every change. Older copies are let go when they are no longer open.
    /// </summary>
    private static string Viewing(McpProject project, string film)
    {
        var folder = Path.Combine(project.Paths.Cache, "viewing");
        Directory.CreateDirectory(folder);

        foreach (var old in Directory.EnumerateFiles(folder, "*.mp4"))
        {
            try
            {
                File.Delete(old);
            }
            catch (IOException)
            {
                // Still open in the player: it goes next time.
            }
            catch (UnauthorizedAccessException)
            {
                // The same, as Windows sometimes says it.
            }
        }

        var copy = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(film)}-{DateTime.UtcNow:yyyyMMddHHmmss}.mp4");
        File.Copy(film, copy, overwrite: true);

        return copy;
    }

    /// <summary>A folder below the server's own, refused when it climbs out of it.</summary>
    private string Below(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || Path.IsPathRooted(folder) || folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            throw new McpException($"'{folder}' is not a folder name. Give a name such as {DefaultFolder}.");

        var full = Path.GetFullPath(Path.Combine(holder.Folder, folder));

        return ProjectPaths.IsInside(full, holder.Folder) && !string.Equals(full.TrimEnd(Path.DirectorySeparatorChar), holder.Folder.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
            ? full
            : throw new McpException($"'{folder}' is outside the folder the server was started in. Give a name such as {DefaultFolder}.");
    }

    /// <summary>A Markdown document inside the server's folder (the project is below it, so it counts too).</summary>
    private string Document(string document)
    {
        if (string.IsNullOrWhiteSpace(document) || document.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            throw new McpException($"'{document}' is not a file name. Give the document, e.g. strategy.md.");

        var full = Path.GetFullPath(Path.IsPathRooted(document) ? document : Path.Combine(holder.Folder, document));

        if (!ProjectPaths.IsInside(full, holder.Folder) && !ProjectPaths.IsInside(full, holder.Project.Root))
            throw new McpException($"'{document}' is outside the folder the server was started in ('{holder.Folder}'). Copy it there first.");

        if (!full.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            throw new McpException($"There is no Markdown document '{full}'. Give a .md file, e.g. strategy.md.");

        return full;
    }

    private static string[] Languages(string text)
        => InitWizard.Languages(text)
            ?? throw new McpException($"'{text}' is not a list of language codes. Give codes such as pl or pl, en.");

    private static string Engine(string name)
    {
        var engine = name.Trim().ToLowerInvariant();

        return VoiceChoices.Engines.Any(e => e.Name == engine)
            ? engine
            : throw new McpException($"'{name}' is not a voice engine. Use piper (free), windows (free), cueline-voice (free), azure, elevenlabs, google or openai.");
    }

    private static string Voice(string engine, string language)
        => VoiceChoices.Suggest(engine, Language.Parse(language)) is { Length: > 0 } voice
            ? voice
            : throw new McpException($"{engine} has no voice to suggest for '{language}'. Choose another engine, or name a voice later with the voices tool.");

    private static string Colour(string value, string role)
        => HexColor.IsWritten(value.Trim())
            ? value.Trim()
            : throw new McpException($"'{value}' is not a colour for {role}. Give it as #rrggbb, e.g. #0a66ff.");

    private static string Named(string value, string what)
        => value.Trim() is { Length: > 0 and <= 200 } named ? named : throw new McpException($"The {what} is empty or too long.");

    /// <summary>A file inside the project, as cueline.json names it: relative, with forward slashes.</summary>
    private static string Relative(McpProject project, string path, string what)
    {
        var full = project.Inside(path);

        if (!File.Exists(full) || !ProjectPaths.IsInside(full, project.Root))
            throw new McpException($"The {what} '{path}' is not a file inside the project ('{project.Root}'). Copy it there first.");

        return Path.GetRelativePath(project.Root, full).Replace('\\', '/');
    }
}

using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;

using Cueline.Render.Scan;

using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Cueline.Cli.Mcp;

/// <summary>
/// The tools <c>cueline mcp</c> offers an agent: knowledge of the project, the commands that act on it,
/// and what they say back, in a shape a program can read.
/// <para>
/// No tool edits a source file (render writes only its own output and log). The agent edits stories with its own tools, so its changes appear where a
/// person reviews them; a tool here that wrote files would be a way around that review. Every command
/// runs in a child process (see <see cref="ChildLauncher.Cueline"/>), in the project, with a time limit.
/// </para>
/// </summary>
internal sealed partial class CuelineTools(ProjectHolder holder, ChildLauncher cueline)
{
    /// <summary>How long a quick command may run: listing, checking, the doctor.</summary>
    internal static readonly TimeSpan Quick = TimeSpan.FromMinutes(2);

    /// <summary>How long a build may run.</summary>
    internal static readonly TimeSpan Building = TimeSpan.FromMinutes(5);

    /// <summary>The longest a render may be allowed, whatever the agent asks.</summary>
    internal const int MaxRenderSeconds = 3600;

    /// <summary>The name of the render log the server keeps in a story's working folder.</summary>
    internal const string ReportFileName = "mcp-render.log";

    /// <summary>The most of one file handed back: a story or page object is never this long.</summary>
    private const int FileLimit = 200_000;

    private static readonly JsonSerializerOptions Listing = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>One render at a time: two at once would share the story's working folder and the browser.</summary>
    private readonly SemaphoreSlim _rendering = new(1, 1);

    /// <summary>The project the tools work on; a server started with no project yet refuses until one is made.</summary>
    private McpProject Project => holder.Project;

    [McpServerTool(Name = "list_stories", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Lists every Cueline story of the project: its slug (what render and read_guide take), class, title and " +
        "chapters per language, number of steps, and the source file(s) that declare it. In a .NET project the stories " +
        "are read from the built test assembly (build it first; the newest build is used unless 'assembly' names one). " +
        "In a project whose cueline.json has \"test.command\" (TypeScript on Playwright Test and @cueline/e2e) the " +
        "tests list and describe them; leave 'assembly' out.")]
    public async Task<StoryList> ListStoriesAsync(
        [Description("The built test assembly (.dll) to read, relative to the project. Leave out to use the newest build, and always in a TypeScript project.")] string? assembly = null,
        CancellationToken cancellationToken = default)
    {
        var (dll, _) = Source(assembly);

        return new StoryList(dll is null ? null : McpPath(dll), await StoriesAsync(dll, cancellationToken));
    }

    [McpServerTool(Name = "read_story", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns the source of one story and of the page objects it uses, with their full paths — what to read " +
        "before changing a story, and the files to edit with your own editing tools. This server never edits source files.")]
    public async Task<StorySource> ReadStoryAsync(
        [Description("The story's slug, as list_stories gives it, e.g. how-to-add-a-customer.")] string slug,
        [Description("The built test assembly (.dll), relative to the project. Leave out to use the newest build.")] string? assembly = null,
        CancellationToken cancellationToken = default)
    {
        RequireSlug(slug);

        var (dll, _) = Source(assembly);
        var story = (await StoriesAsync(dll, cancellationToken)).FirstOrDefault(s => s.Slug == slug)
            ?? throw new McpException($"No story publishes as '{slug}'. Call list_stories for the slugs there are.");

        var files = story.Source.Select(path => File(Project.Inside(path))).ToList();
        var text = string.Join('\n', files.Select(f => f.Content));
        var used = Project.PageObjects()
            .Where(p => Regex.IsMatch(text, $@"\b{Regex.Escape(p.Name)}\b"))
            .Select(p => p.Path)
            .Distinct(StringComparer.Ordinal)
            .Select(path => File(Project.Inside(path)))
            .ToList();

        return new StorySource(slug, story.Type, files, used);
    }

    [McpServerTool(Name = "list_page_objects", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Lists the project's page objects and how each reaches the camera: 'inheritance' (: PlaywrightPageObject or : DesktopObject; " +
        "extends PageObject in TypeScript), 'composition' (handed an ICamera; in TypeScript a constructor given the Stage " +
        "or the Camera), or 'page' (in a Pages folder). Reuse them, and write new ones in the style the project already uses.")]
    public IReadOnlyList<PageObjectFile> ListPageObjects() => Project.PageObjects();

    [McpServerTool(Name = "render", Destructive = true, Idempotent = false, OpenWorld = true)]
    [Description(
        "Builds the test project (a .NET one; a TypeScript project has nothing to build) and runs 'cueline render' for " +
        "one story. Use framesOnly=true (the default) while " +
        "writing: one quick browser run that photographs each step and writes guide.md, with no speech and no film. " +
        "Returns success, the guides written, and on failure a structured 'failure': step number, cue, the locator it " +
        "waited for, the exception message, the source file:line and a screenshot of the page — fix the code there " +
        "and render again. Build errors come back as 'buildErrors'. Long renders report progress.")]
    public async Task<RenderResult> RenderAsync(
        [Description("The story's slug, as list_stories gives it.")] string slug,
        [Description("One language instead of every one, e.g. en.")] string? language = null,
        [Description("Only the written guide: photograph each step in the browser, no narration, no film. Quick and free. Default true.")] bool framesOnly = true,
        [Description("Make the film without narration (ignored with framesOnly).")] bool silent = false,
        [Description("Build the .NET test project first, so the render plays the code as it is now. Default true.")] bool build = true,
        [Description("The built test assembly (.dll), relative to the project. Leave out to use the newest build, and always in a TypeScript project.")] string? assembly = null,
        [Description("Stop the render after this many seconds. Default 900, at most 3600.")] int timeoutSeconds = 900,
        IProgress<ProgressNotificationValue>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var story = RequireSlug(slug);

        if (language is not null)
            language = Language(language);

        var (dll, projectFile) = await SourceBuiltAsync(assembly, build, cancellationToken);

        if (!await _rendering.WaitAsync(0, cancellationToken))
            throw new McpException("A render is already running. Wait for it to finish, then render again.");

        try
        {
            return await RunRenderAsync(story, language, framesOnly, silent, build, dll, projectFile, timeoutSeconds, progress, cancellationToken);
        }
        finally
        {
            _rendering.Release();
        }
    }

    /// <summary>The <c>cueline render</c> command line for a story.</summary>
    private static List<string> RenderArguments(string slug, string? dll, string? language, bool framesOnly, bool silent)
    {
        // A project played through "test.command" is rendered by slug alone: its tests play the story.
        List<string> arguments = dll is null ? ["render", slug] : ["render", dll, slug];

        if (language is not null)
            arguments.AddRange(["--lang", language]);

        if (framesOnly)
            arguments.Add("--frames-only");
        else if (silent)
            arguments.Add("--silent");

        return arguments;
    }

    private async Task<RenderResult> RunRenderAsync(
        StorySlug slug,
        string? language,
        bool framesOnly,
        bool silent,
        bool build,
        string? dll,
        string? projectFile,
        int timeoutSeconds,
        IProgress<ProgressNotificationValue>? progress,
        CancellationToken cancellationToken)
    {
        var gate = new object();
        var reported = 0;
        var last = DateTime.MinValue;

        // Lines arrive on two threads, one per output stream: the count rises by one each, in order,
        // and a chatty test run is told at most a few times a second.
        void Say(string message, bool always = false)
        {
            lock (gate)
            {
                var now = DateTime.UtcNow;

                if (!always && now - last < TimeSpan.FromMilliseconds(250))
                    return;

                last = now;
                progress?.Report(new ProgressNotificationValue { Progress = ++reported, Message = message });
            }
        }

        if (build && projectFile is not null)
        {
            Say($"building {Path.GetFileName(projectFile)}", always: true);

            var built = await ChildProcess.RunAsync(
                new ChildLauncher("dotnet", []),
                ["build", projectFile, .. BuildOptionsFor(dll!), "--nologo", "-v:q", "-clp:NoSummary", "-nodeReuse:false"],
                Project.Root, Building, line: null, cancellationToken);

            if (!built.Succeeded)
                return RenderResult.BuildFailed(slug, BuildErrors(built), built.Tail(40), built.TimedOut);
        }

        var work = Project.Paths.WorkFor(slug);

        ClearFailures(work);

        var arguments = RenderArguments(slug, dll, language, framesOnly, silent);

        var started = DateTime.UtcNow;
        var limit = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 30, MaxRenderSeconds));
        // Progress arrives a line at a time: a private key across lines is hidden whole, not line by line.
        var hider = new SecretDetectors.LineByLine();
        var run = await ChildProcess.RunAsync(cueline, arguments, Project.Root, limit, line =>
        {
            if (hider.Next(line) is { } shown)
                Say(shown);
        }, cancellationToken);

        var report = Keep(work, arguments, run);
        var failures = Failures(work).ToList();
        var guides = Guides(slug, since: started).ToList();

        return new RenderResult(
            run.Succeeded,
            slug,
            framesOnly ? "frames-only" : silent ? "film, silent" : "film",
            run.ExitCode,
            run.TimedOut,
            Math.Round(run.Elapsed.TotalSeconds, 1),
            [],
            failures.FirstOrDefault(),
            failures.Count > 1 ? failures.Skip(1).ToList() : [],
            run.Succeeded ? null : Error(run),
            guides,
            report,
            run.Tail(run.Succeeded ? 15 : 60),
            Next(run, failures, framesOnly));
    }

    [McpServerTool(Name = "read_guide", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns the written guide (guide.md) a render made for a story in one language, and the paths of its step " +
        "pictures — read it to check that each step says and shows what it should.")]
    public GuideText ReadGuide(
        [Description("The story's slug.")] string slug,
        [Description("The language; the project's first language when left out.")] string? language = null)
    {
        var story = RequireSlug(slug);

        var spoken = Language(language ?? Project.Config.Languages.FirstOrDefault() ?? "en");

        // Wherever "paths.film" put it: a guide is named after its film when films share a folder.
        var (film, files) = StoryFilms.Guide(Project.Root, Project.Config, story, spoken)
            ?? throw new McpException(
                $"There is no guide for '{slug}' in '{spoken}' yet (under '{Project.Paths.Films}'). Render it first: render with framesOnly.");
        var folder = Project.Inside(film.Folder);
        var page = Path.Combine(folder, files.Page);
        var frames = Path.Combine(folder, files.Frames);
        var pictures = Directory.Exists(frames)
            ? Directory.EnumerateFiles(frames, "*.png").Order(StringComparer.Ordinal).ToList()
            : [];

        return new GuideText(page, spoken, Limited(System.IO.File.ReadAllText(page)), pictures, System.IO.File.GetLastWriteTimeUtc(page));
    }

    [McpServerTool(Name = "read_report", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Returns what the last render of a story printed (its report: narration, stills, guides, films, warnings) and " +
        "where it stopped if it failed — the same structured failure render returns.")]
    public ReportText ReadReport([Description("The story's slug.")] string slug)
    {
        RequireSlug(slug);

        var work = Project.Inside(Project.Paths.WorkFor(slug));
        var log = Path.Combine(work, ReportFileName);

        return new ReportText(
            slug,
            System.IO.File.Exists(log) ? log : null,
            System.IO.File.Exists(log) ? Limited(System.IO.File.ReadAllText(log)) : "No render of this story was run through this server yet.",
            Failures(work).ToList());
    }

    [McpServerTool(Name = "doctor", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Runs 'cueline doctor': checks what this machine is missing to render (ffmpeg, the browser, voices, keys) and " +
        "names the command that fixes each. It installs nothing; tell the person what to run.")]
    public async Task<CommandOutput> DoctorAsync(CancellationToken cancellationToken = default)
        => Output(await ChildProcess.RunAsync(cueline, ["doctor"], Project.Root, Quick, null, cancellationToken));

    [McpServerTool(Name = "lexicon_check", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description(
        "Runs 'cueline lexicon check': lists words in the stories' cues that a voice will likely say wrong (brands, " +
        "abbreviations), so you can add them to the lexicon or respell them in brackets in the cue. With 'sentence', " +
        "before any story says it, runs 'cueline lexicon show' instead: what the voice of 'language' will be sent " +
        "for that one sentence, with every lexicon entry it uses. Nothing is spoken and nothing is paid.")]
    public async Task<CommandOutput> LexiconCheckAsync(
        [Description("One story's slug; every story when left out.")] string? slug = null,
        [Description("The built test assembly (.dll), relative to the project. Leave out to use the newest build, and always in a TypeScript project.")] string? assembly = null,
        [Description("One sentence to check instead of the stories, e.g. 'Open the report for March.' At most 500 characters.")] string? sentence = null,
        [Description("The language the sentence is in, e.g. pl; the project's first language when left out.")] string? language = null,
        CancellationToken cancellationToken = default)
    {
        if (sentence is not null)
        {
            if (string.IsNullOrWhiteSpace(sentence) || sentence.Length > 500)
                throw new McpException("A sentence to check is one line of narration, at most 500 characters.");

            List<string> show = ["lexicon", "show"];

            if (language is not null)
                show.AddRange(["--lang", Language(language)]);

            show.Add(sentence);

            return Output(await ChildProcess.RunAsync(cueline, show, Project.Root, Quick, null, cancellationToken));
        }

        if (slug is not null)
            RequireSlug(slug);

        // In a TypeScript project the tests describe each story, which takes a run of the test command each.
        var (dll, _) = Source(assembly);
        List<string> arguments = dll is null ? ["lexicon", "check"] : ["lexicon", "check", dll];

        if (slug is not null)
            arguments.Add(slug);

        return Output(await ChildProcess.RunAsync(cueline, arguments, Project.Root, dll is null ? Building : Quick, null, cancellationToken));
    }

    [McpServerTool(Name = "voices", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description(
        "Runs 'cueline voices': lists the voices of each language's speech engine as cueline.json configures it, " +
        "or of another engine (e.g. azure) before cueline.json names one. A cloud engine is asked for its list " +
        "with the project's own key; nothing is changed. With 'voice', instead of the list, one short sample " +
        "sentence is spoken in that voice and saved as a file to listen to; a cloud engine bills its characters.")]
    public async Task<CommandOutput> VoicesAsync(
        [Description("One language instead of every one, e.g. pl. Required with 'voice'.")] string? language = null,
        [Description("The engine to list or to sample, e.g. azure, piper; the one cueline.json names when left out.")] string? engine = null,
        [Description("A voice to hear, e.g. pl-PL-AgnieszkaNeural: speaks one sample sentence in 'language' and returns the file.")] string? voice = null,
        CancellationToken cancellationToken = default)
    {
        List<string> arguments = ["voices"];

        if (language is not null)
            language = Language(language);

        if (engine is not null && !NamePattern().IsMatch(engine))
            throw new McpException($"'{engine}' is not an engine's name, such as azure or piper.");

        if (voice is not null)
        {
            if (!NamePattern().IsMatch(voice))
                throw new McpException($"'{voice}' is not a voice's name, such as pl-PL-AgnieszkaNeural.");

            if (language is null)
                throw new McpException("A sample is spoken in one language: give 'language' too.");

            arguments.AddRange(["--sample", language, "--voice", voice]);
        }
        else if (language is not null)
        {
            arguments.AddRange(["--lang", language]);
        }

        if (engine is not null)
            arguments.AddRange(["--engine", engine]);

        return Output(await ChildProcess.RunAsync(cueline, arguments, Project.Root, Quick, null, cancellationToken));
    }
}

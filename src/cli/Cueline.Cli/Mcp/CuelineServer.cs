using System.ComponentModel;
using System.Reflection;

using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Cueline.Cli.Mcp;

/// <summary>
/// <c>cueline mcp</c>: a Model Context Protocol server over standard input and output, for an AI agent
/// in an editor — Claude Code, VS Code, any client that speaks MCP.
/// <para>
/// The agent reads the project's stories and page objects, renders a story, reads the guide and the
/// report, and — when a step fails — gets back where and why, so it can fix the code and render again.
/// It pays for that once, while the story is written. The recording itself has no AI in it: a story is
/// ordinary code, played the same way every time, and no model looks for a selector while it plays.
/// </para>
/// </summary>
internal static class CuelineServer
{
    /// <summary>The server's name, as clients list it.</summary>
    public const string Name = "cueline";

    /// <summary>Starts the server on standard input and output, and serves until the client goes.</summary>
    /// <param name="rest">The arguments after <c>mcp</c>: <c>--project &lt;folder&gt;</c>, <c>--assembly &lt;dll&gt;</c>.</param>
    public static async Task<int> RunAsync(string[] rest)
    {
        ArgumentNullException.ThrowIfNull(rest);

        var beginner = rest.Contains(BeginnerFlag, StringComparer.Ordinal);
        var folder = Arguments.Option(rest, "--project") ?? Directory.GetCurrentDirectory();
        ProjectHolder holder;

        try
        {
            holder = beginner
                ? ProjectHolder.ForBeginner(folder)
                : new ProjectHolder(folder, McpProject.Open(folder, Arguments.Option(rest, "--assembly")));
        }
        catch (ModelContextProtocol.McpException ex)
        {
            // Said before any client is connected, so as a sentence on the command line.
            throw new CuelineException(ex.Message);
        }

        // Standard output is the protocol from here on. Anything Cueline itself prints goes to the
        // error stream, which clients show as the server's log; the transport writes the real output.
        Console.SetOut(Console.Error);
        Console.Error.WriteLine(holder.Current is { } found
            ? $"cueline mcp  serving {found.Root}"
            : $"cueline mcp  no project yet in {holder.Folder}; create_project makes one");

        using var stop = new CancellationTokenSource();

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };

        await using var transport = new StdioServerTransport(Name);
        await using var server = McpServer.Create(transport, Options(holder, ChildLauncher.Cueline(), beginner));

        try
        {
            await server.RunAsync(stop.Token);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // Stopped at the keyboard.
        }

        return 0;
    }

    /// <summary>
    /// Everything the server offers — tools, resources and the prompts — for one project. Separate from
    /// <see cref="RunAsync"/> so a test can serve it over any transport.
    /// </summary>
    /// <param name="root">A folder inside the project.</param>
    /// <param name="assembly">The built test assembly to use, or <c>null</c> to find the newest.</param>
    /// <param name="cueline">How to start <c>cueline</c> for the commands, or <c>null</c> for this one.</param>
    /// <summary>
    /// The flag that adds the tools for a person who does not program (<see cref="BeginnerTools"/>):
    /// making the project, its look, connecting a voice, opening the film. Without it the server
    /// writes no file at all, as a developer's review expects.
    /// </summary>
    public const string BeginnerFlag = "--beginner";

    internal static McpServerOptions Options(string root, string? assembly = null, ChildLauncher? cueline = null)
        => Options(new ProjectHolder(root, McpProject.Open(root, assembly)), cueline ?? ChildLauncher.Cueline(), beginner: false);

    /// <summary>The server for a person who does not program, started in <paramref name="folder"/>, which may have no project yet.</summary>
    internal static McpServerOptions BeginnerOptions(string folder, ChildLauncher? cueline = null, KeyWindow.Opener? opener = null, string? films = null)
    {
        return Options(ProjectHolder.ForBeginner(folder, films), cueline ?? ChildLauncher.Cueline(), beginner: true, opener);
    }

    private static McpServerOptions Options(ProjectHolder holder, ChildLauncher cueline, bool beginner, KeyWindow.Opener? opener = null)
    {
        var collection = new McpServerPrimitiveCollection<McpServerTool>();

        Add(collection, new CuelineTools(holder, cueline));

        if (beginner)
            Add(collection, new BeginnerTools(holder, cueline, opener ?? KeyWindow.OpenInBrowser));

        return new McpServerOptions
        {
            ServerInfo = new Implementation
            {
                Name = Name,
                Title = "Cueline",
                Version = PackageVersion.Current,
            },
            ServerInstructions = beginner ? HouseRules.Instructions + HouseRules.Beginner : HouseRules.Instructions,
            ToolCollection = collection,
            ResourceCollection = Resources(holder),
            PromptCollection = Prompts(holder),
        };
    }

    private static void Add<T>(McpServerPrimitiveCollection<McpServerTool> collection, T tools)
        where T : class
    {
        foreach (var method in typeof(T).GetMethods(BindingFlags.Instance | BindingFlags.Public)
                     .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null))
        {
            collection.Add(McpServerTool.Create(method, tools));
        }
    }

    /// <summary>
    /// The resources. Read when they are asked for, not when the server starts: a beginner's server
    /// may start before its project exists.
    /// </summary>
    private static McpServerResourceCollection Resources(ProjectHolder holder)
    {
        bool IsContract() => holder.Current?.IsContract ?? false;
        string Config() => holder.Current is { } project
            ? Path.Combine(project.Root, Cueline.Artifacts.ProjectConfig.FileName)
            : Path.Combine(holder.Folder, Cueline.Artifacts.ProjectConfig.FileName);

        return
        [
            Resource("cueline://docs/writing-stories", "writing-stories", "text/markdown",
                "The house rules of a Cueline story: steps, a cue per language, page objects and the camera, redaction, frames-only first.",
                () => HouseRules.RulesFor(IsContract())),
            Resource("cueline://docs/readme", "readme", "text/markdown",
                "Cueline's documentation in this project's language (C# or TypeScript): the story API, the camera, insets and clips, redaction, voices, what render does.",
                () => IsContract() ? Embedded("TypeScript.md") : Documentation()),
            Resource("cueline://schema/cueline.json", "cueline-schema", "application/schema+json",
                "The JSON schema of cueline.json: every setting, its type, default and allowed values.",
                () => ConfigSchema.Text),
            Resource("cueline://project/cueline.json", "project-config", "application/json",
                "This project's own cueline.json: its languages, voices, capture size, look and paths.",
                () => File.Exists(Config()) ? File.ReadAllText(Config()) : "{}"),
            McpServerResource.Create(
                ([Description("The part of the guide, by name, as the resource's description lists them.")] string part)
                    => GuidePart(part),
                new McpServerResourceCreateOptions
                {
                    UriTemplate = AgentGuideUri + "{part}",
                    Name = "agent-guide",
                    MimeType = "text/markdown",
                    Description = $"The guide for coding agents, one part each: {string.Join(", ", GuideParts.Select(p => $"{p} ({GuideTitle(p)})"))}.",
                }),
        ];
    }

    private const string DocsPrefix = "docs/";

    /// <summary>
    /// The pages of <c>docs/</c> the tool carries (embedded, without the index), in the order the index
    /// <c>docs/README.md</c> lists them; a page the index does not list comes last, by name.
    /// </summary>
    internal static IReadOnlyList<string> DocumentationPages { get; } = OrderedPages();

    private static string[] OrderedPages()
    {
        var index = Embedded(DocsPrefix + "README.md");

        return
        [
            .. typeof(CuelineServer).Assembly.GetManifestResourceNames()
                .Where(n => n.StartsWith(DocsPrefix, StringComparison.Ordinal)
                    && n.EndsWith(".md", StringComparison.Ordinal)
                    && !string.Equals(n, DocsPrefix + "README.md", StringComparison.Ordinal))
                .Select(n => n[DocsPrefix.Length..])
                .OrderBy(page => index.IndexOf("](" + page + ")", StringComparison.Ordinal) is var at and >= 0 ? at : int.MaxValue)
                .ThenBy(page => page, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// The whole documentation, for <c>cueline://docs/readme</c>: the README, which is only the front
    /// page, then every page of <c>docs/</c> after a line that names its file — an agent connected to
    /// the server has no repository to follow the README's links into.
    /// </summary>
    internal static string Documentation()
    {
        var text = new System.Text.StringBuilder(Embedded("README.md"));

        foreach (var page in DocumentationPages)
        {
            text.Append("\n\n---\n\n<!-- docs/").Append(page).Append(" -->\n\n").Append(Embedded(DocsPrefix + page));
        }

        return text.ToString();
    }

    /// <summary>Where the parts of the agent guide are served: <c>cueline://docs/agent-guide/&lt;part&gt;</c>.</summary>
    internal const string AgentGuideUri = "cueline://docs/agent-guide/";

    /// <summary>
    /// The parts of the agent guide the tool carries (<c>docs/agent-guide</c>, embedded), by name:
    /// the file's name without <c>.md</c>, in small letters — <c>readme</c>, <c>02-scenes-and-animations</c>.
    /// </summary>
    internal static IReadOnlyList<string> GuideParts { get; } =
        [.. typeof(CuelineServer).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(GuidePrefix, StringComparison.Ordinal) && n.EndsWith(".md", StringComparison.Ordinal))
            .Select(n => n[GuidePrefix.Length..^".md".Length].ToLowerInvariant())
            .Order(StringComparer.Ordinal)];

    private const string GuidePrefix = "agent-guide/";

    /// <summary>A part's title, from its first heading without the number: "Render and checks".</summary>
    private static string GuideTitle(string part)
    {
        var heading = GuidePart(part).TrimStart().Split('\n')[0].TrimStart('#', ' ').Trim();

        return heading.Length > 0 && char.IsDigit(heading[0])
            ? heading.TrimStart("0123456789".ToCharArray()).TrimStart(' ', '–', '-')
            : heading;
    }

    /// <summary>One part of the agent guide, by its name in <see cref="GuideParts"/>.</summary>
    /// <exception cref="ModelContextProtocol.McpException">When there is no such part; the message lists those there are.</exception>
    internal static string GuidePart(string part)
    {
        var asked = (part ?? string.Empty).Trim().ToLowerInvariant();
        var name = typeof(CuelineServer).Assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.StartsWith(GuidePrefix, StringComparison.Ordinal)
                && string.Equals(n[GuidePrefix.Length..], asked + ".md", StringComparison.OrdinalIgnoreCase));

        return name is null
            ? throw new ModelContextProtocol.McpException(
                $"There is no part '{part}' of the agent guide. The parts are: {string.Join(", ", GuideParts)}.")
            : Embedded(name);
    }

    private static McpServerPrimitiveCollection<McpServerPrompt> Prompts(ProjectHolder holder)
    {
        // Read when a prompt is asked for: a beginner's project may not exist when the server starts.
        McpProject Project() => holder.Project;

        return
        [
            McpServerPrompt.Create(
                ([Description("The feature the story should show a user, in a sentence: e.g. 'exporting the monthly report as CSV'.")] string feature)
                    => HouseRules.WriteStory(feature, Project().Config.Languages, Project().IsContract),
                new McpServerPromptCreateOptions
                {
                    Name = "write_story",
                    Title = "Write a story for a feature",
                    Description = "Write a new Cueline story for a feature, following the project's house rules, and render it frames-only until it plays.",
                }),
            McpServerPrompt.Create(
                ([Description("What the scene or board should show and how it moves, in a sentence or two: e.g. 'a diagram of the three services, its lines lighting up one after another'.")] string scene)
                    => HouseRules.MakeScene(scene, Project().Config.Encoding.Fps, GuidePart(ScenesPart)),
                new McpServerPromptCreateOptions
                {
                    Name = "make_scene",
                    Title = "Make an animated scene/board that records smoothly",
                    Description = "Make an animated HTML scene or board for a film, by the rules that keep its motion smooth when it is recorded frame by frame, and check it after the render.",
                }),
        ];
    }

    /// <summary>The part of the agent guide the <c>make_scene</c> prompt carries.</summary>
    private const string ScenesPart = "02-scenes-and-animations";

    private static McpServerResource Resource(string uri, string name, string mime, string description, Func<string> read)
        => McpServerResource.Create(read, new McpServerResourceCreateOptions
        {
            UriTemplate = uri,
            Name = name,
            MimeType = mime,
            Description = description,
        });

    private static string Embedded(string name)
    {
        using var stream = typeof(CuelineServer).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"'{name}' is not embedded in the tool.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}

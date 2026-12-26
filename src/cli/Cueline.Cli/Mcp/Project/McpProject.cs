using System.Text.RegularExpressions;

using Cueline.Artifacts;

using ModelContextProtocol;

namespace Cueline.Cli.Mcp;

/// <summary>
/// The one project a <c>cueline mcp</c> server serves, and the fence around it.
/// <para>
/// Everything an agent may read through the server is inside one of three folders: the project
/// (the folder <c>cueline.json</c> is in), its cache, and the folder its films go to — which by
/// default is at the root of the repository, outside the project. A path that resolves anywhere
/// else, by <c>..</c>, by an absolute path or through a link, is refused before anything is opened.
/// No source file is ever written through the server: the agent edits files with its own tools, where its
/// changes show up for review like anybody else's.
/// </para>
/// </summary>
internal sealed partial class McpProject
{
    /// <summary>Folders never searched for source: build output, caches, dependencies.</summary>
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".git", ".vs", ".idea", "node_modules", ProjectPaths.FolderName, "artifacts", "TestResults",
    };

    private McpProject(string root, ProjectConfig config, ProjectPaths paths, string? assembly)
    {
        Root = root;
        Config = config;
        Paths = paths;
        PinnedAssembly = assembly;
    }

    /// <summary>The folder <c>cueline.json</c> is in.</summary>
    public string Root { get; }

    /// <summary>What <c>cueline.json</c> says.</summary>
    public ProjectConfig Config { get; }

    /// <summary>Every folder the project uses.</summary>
    public ProjectPaths Paths { get; }

    /// <summary>The test assembly named when the server was started, or <c>null</c> to find one.</summary>
    public string? PinnedAssembly { get; }

    /// <summary>
    /// Whether the stories are played through <c>"test.command"</c> in cueline.json — a TypeScript
    /// project on Playwright Test and <c>@cueline/e2e</c>, or any other language — rather than read from
    /// a built .NET assembly. Such a project has no assembly and nothing to build: its tests are asked.
    /// </summary>
    public bool IsContract => !string.IsNullOrWhiteSpace(Config.Test.Command);

    /// <summary>
    /// Finds the project from a folder inside it, walking up to <c>cueline.json</c> as every other
    /// command does.
    /// </summary>
    /// <param name="from">Where to start looking.</param>
    /// <param name="assembly">The built test assembly to use, or <c>null</c> to find the newest one.</param>
    public static McpProject Open(string from, string? assembly)
    {
        var start = Path.GetFullPath(from);
        var root = ProjectRoot.Find(start)
            ?? throw new CuelineException(
                $"There is no cueline.json in '{start}' or above it. Start 'cueline mcp' in the project's folder, " +
                "or name it: cueline mcp --project <folder>. For a person who does not program, start " +
                "'cueline mcp --beginner' to create a project.");

        var config = ProjectConfig.Load(root);
        var project = new McpProject(root, config, ProjectPaths.For(root, config), null);

        if (assembly is not null && project.IsContract)
            throw NoAssembly(root);

        return assembly is null ? project : new McpProject(root, config, project.Paths, project.Runnable(assembly));
    }

    /// <summary>The folders a path may resolve into.</summary>
    public IReadOnlyList<string> Fence => [Root, Paths.Cache, Paths.Films];

    /// <summary>
    /// The full path of a file the agent named — relative to the project, or absolute — provided it
    /// lies inside <see cref="Fence"/>; otherwise refused, with nothing opened.
    /// </summary>
    public string Inside(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new McpException("No path was given.");

        if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            throw new McpException($"'{path}' is not a path.");

        var full = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(Root, path));

        if (!Allowed(full))
            throw Refused(path);

        // A link inside the project that points out of it is a way out of it.
        var target = Linked(full);

        if (target is not null && !Allowed(target))
            throw Refused(path);

        return full;
    }

    /// <summary>A path as the agent is shown it: absolute, so it can be opened as it stands.</summary>
    public static string Shown(string path) => Path.GetFullPath(path);

    /// <summary>
    /// The built test assembly to run: the one named when the server started, the one the agent names,
    /// or else the newest build of the project's test projects.
    /// </summary>
    /// <param name="asked">What the agent named, or <c>null</c>.</param>
    public (string Assembly, string? ProjectFile) Assembly(string? asked)
    {
        if (IsContract)
            throw NoAssembly(Root);

        if ((asked is null ? PinnedAssembly : Runnable(asked)) is { } named)
        {
            if (!File.Exists(named))
                throw new McpException($"There is no assembly at '{named}'. Build the project first, or name the .dll under its bin folder.");

            return (named, ProjectFileOf(named));
        }

        var found = ProjectFiles()
            .Select(project => (Project: project, Dll: NewestBuildOf(project)))
            .Where(p => p.Dll is not null)
            .OrderByDescending(p => References(p.Project, "Cueline"))
            .ThenByDescending(p => File.GetLastWriteTimeUtc(p.Dll!))
            .FirstOrDefault();

        return found.Dll is null
            ? throw new McpException(
                $"No built test assembly was found under '{Root}'. Build the project that holds the stories " +
                "(dotnet build), or name the assembly: the 'assembly' argument, or cueline mcp --assembly <dll>.")
            : (found.Dll, found.Project);
    }

    /// <summary>
    /// A test assembly the agent may have run: a <c>.dll</c> inside the project itself — run, not only
    /// read, so never one in the cache or the films folder, and never anywhere else.
    /// </summary>
    private string Runnable(string asked)
    {
        var named = Inside(asked);

        if (!ProjectPaths.IsInside(named, Root)
            || ProjectPaths.IsInside(named, Paths.Cache)
            || ProjectPaths.IsInside(named, Paths.Films)
            || !named.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            throw new McpException($"'{asked}' is not a .dll inside the project. Name the test assembly under the project's bin folder.");
        }

        return named;
    }

    /// <summary>
    /// Every source file of the project, with build output, dependencies and caches left out: C# for a
    /// .NET project, TypeScript and JavaScript for one played through <c>"test.command"</c>.
    /// </summary>
    public IEnumerable<string> SourceFiles()
        => IsContract
            ? Files(Root, "*.*").Where(f => Scripts.Contains(Path.GetExtension(f)) && !f.EndsWith(".d.ts", StringComparison.OrdinalIgnoreCase))
            : Files(Root, "*.cs");

    /// <summary>
    /// The files that declare a story played through <c>"test.command"</c>: a <c>story(test, 'Name', ...)</c>
    /// whose name makes this slug, the way <c>@cueline/e2e</c> makes it, or whose options say
    /// <c>slug: '...'</c>.
    /// </summary>
    /// <param name="slug">What the story publishes as.</param>
    public IReadOnlyList<string> DeclaringStory(string slug)
        => [.. SourceFiles().Where(file =>
        {
            var text = Read(file);

            return ScriptStory().Matches(text).Any(m => ScriptSlug(m.Groups["name"].Value) == slug)
                || ScriptSlugOption().Matches(text).Any(m => m.Groups["slug"].Value.Trim() == slug);
        })];

    /// <summary>The slug <c>@cueline/e2e</c> gives a story's name: words joined by hyphens, or the .NET rule for a class name.</summary>
    internal static string ScriptSlug(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        var trimmed = name.Trim();

        return trimmed.Any(char.IsWhiteSpace)
            ? string.Join('-', Regex.Split(trimmed.ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(w => w.Length > 0))
            : Slug.From(trimmed);
    }

    private static McpException NoAssembly(string root)
        => new($"'{root}' plays its stories through \"test.command\" in cueline.json, so there is no assembly to name: " +
            "leave 'assembly' out, and the tests are asked.");

    /// <summary>Reads a file of the project as text.</summary>
    public static string Read(string file) => File.ReadAllText(file);

    private bool Allowed(string full) => Fence.Any(folder => ProjectPaths.SamePlace(full, folder) || ProjectPaths.IsInside(full, folder));

    /// <summary>
    /// Where a link finally points — the path itself, or a folder between it and the fenced folder it
    /// is in — or <c>null</c> when nothing on the way is a link. Links above the fence are the
    /// machine's business: a project kept on a linked drive is still the project.
    /// </summary>
    private string? Linked(string full)
    {
        var remainder = string.Empty;

        for (var at = full; at is not null && Fence.Any(folder => ProjectPaths.IsInside(at, folder)); at = Path.GetDirectoryName(at))
        {
            FileSystemInfo info = Directory.Exists(at) ? new DirectoryInfo(at) : new FileInfo(at);

            if (info.Exists && info.LinkTarget is not null && info.ResolveLinkTarget(returnFinalTarget: true) is { } target)
                return Path.GetFullPath(Path.Combine(target.FullName, remainder));

            remainder = remainder.Length == 0 ? Path.GetFileName(at) : Path.Combine(Path.GetFileName(at), remainder);
        }

        return null;
    }

    private static McpException Refused(string path)
        => new($"'{path}' is outside the project. The server reads only the project's own folder, its cache and its films.");

    private static IEnumerable<string> Files(string folder, string pattern)
    {
        var pending = new Stack<string>();
        pending.Push(folder);

        while (pending.Count > 0)
        {
            var current = pending.Pop();

            IEnumerable<string> files, folders;

            try
            {
                files = Directory.EnumerateFiles(current, pattern).Order(StringComparer.Ordinal).ToList();
                folders = Directory.EnumerateDirectories(current).Order(StringComparer.Ordinal).ToList();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                continue;
            }

            foreach (var file in files)
                yield return file;

            foreach (var child in folders.Reverse())
            {
                // A link to a folder is never followed: it may lead out of the project.
                if (Skipped.Contains(Path.GetFileName(child)) || new DirectoryInfo(child).LinkTarget is not null)
                    continue;

                pending.Push(child);
            }
        }
    }

    /// <summary>The project file a built assembly came from: the nearest one above its bin folder.</summary>
    private string? ProjectFileOf(string assembly)
    {
        var name = Path.GetFileNameWithoutExtension(assembly);

        for (var at = Path.GetDirectoryName(assembly); at is not null && (ProjectPaths.SamePlace(at, Root) || ProjectPaths.IsInside(at, Root)); at = Path.GetDirectoryName(at))
        {
            var projects = Directory.EnumerateFiles(at, "*.csproj").ToList();

            if (projects.Count > 0)
                return projects.FirstOrDefault(p => AssemblyNameOf(p) == name) ?? projects[0];
        }

        return null;
    }

    /// <summary>The newest built assembly of a project, under its bin folder, or <c>null</c>.</summary>
    private static string? NewestBuildOf(string project)
    {
        var bin = Path.Combine(Path.GetDirectoryName(project)!, "bin");

        if (!Directory.Exists(bin))
            return null;

        var name = AssemblyNameOf(project) + ".dll";

        return Directory.EnumerateFiles(bin, name, SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}ref{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static string AssemblyNameOf(string project)
    {
        var named = AssemblyName().Match(Read(project));

        return named.Success ? named.Groups["name"].Value.Trim() : Path.GetFileNameWithoutExtension(project);
    }

    private static bool References(string project, string what) => Read(project).Contains(what, StringComparison.Ordinal);

    /// <summary>The extensions of a TypeScript or JavaScript source file.</summary>
    private static readonly HashSet<string> Scripts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ts", ".tsx", ".mts", ".cts", ".js", ".jsx", ".mjs", ".cjs",
    };

    [GeneratedRegex(@"\bstory\s*\(\s*[\w.]+\s*,\s*(?<q>['""`])(?<name>(?:(?!\k<q>).)+)\k<q>")]
    private static partial Regex ScriptStory();

    [GeneratedRegex(@"\bslug\s*:\s*(?<q>['""`])(?<slug>(?:(?!\k<q>).)+)\k<q>")]
    private static partial Regex ScriptSlugOption();

    [GeneratedRegex(@"\bclass\s+(?<name>[A-Z]\w*)\s*(?:<[^>{]*>)?\s*(?:extends\s+(?<base>[\w.]+))?")]
    private static partial Regex ScriptClass();

    [GeneratedRegex(@"\bconstructor\s*\([^)]*:\s*(?:Stage|Camera)\b")]
    private static partial Regex ScriptCamera();

    [GeneratedRegex(@"<AssemblyName>(?<name>[^<]+)</AssemblyName>")]
    private static partial Regex AssemblyName();

    [GeneratedRegex(@"\b(?:class|record)\s+(?<name>[A-Z]\w*)\s*(?:<[^>]*>)?\s*(?:\((?<parameters>[^)]*)\))?\s*(?::\s*(?<bases>[^{\r\n]+))?")]
    private static partial Regex Declaration();
}

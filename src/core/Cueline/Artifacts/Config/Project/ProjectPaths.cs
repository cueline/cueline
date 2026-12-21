using System.Runtime.CompilerServices;

namespace Cueline.Artifacts;

/// <summary>
/// Every folder a project uses, worked out once from <c>cueline.json</c>.
/// <para>
/// One folder, <c>.cueline</c>, beside <c>cueline.json</c>, holds everything of Cueline's that is not
/// a story or a page object — the way <c>.github</c> or <c>.vscode</c> hold theirs:
/// </para>
/// <code>
/// project/
///   cueline.json        the settings, and the mark of the project's root
///   .cueline/
///     scripts/          helper scripts, committed       {scripts}
///     assets/           boards, slides, logos, committed {assets}
///     cache/            made again whenever needed, never committed
///       work/&lt;slug&gt;/    a story's working files: steps, voice, recording, timeline
///       speech/         every clip ever said
///       tmp/            files that live for one command
/// repository/artifacts/films/&lt;slug&gt;/&lt;language&gt;/   the finished films
/// </code>
/// <para>
/// Worked out in one place because two processes need the same answer: the test that records
/// writes into the working folder and the command line that cuts reads from it. Each one computing
/// it on its own is how they come to disagree.
/// </para>
/// </summary>
/// <param name="Root">The project: the folder <c>cueline.json</c> is in.</param>
/// <param name="Films">Where finished films go, a folder per story and language below it.</param>
/// <param name="Cache">Where everything that can be made again is kept.</param>
/// <param name="Assets">Where pictures, pages and animations stories use are kept.</param>
/// <param name="Scripts">Where helper scripts are kept.</param>
/// <param name="Speech">Where spoken clips are kept.</param>
internal sealed record ProjectPaths(
    string Root,
    string Films,
    string Cache,
    string Assets,
    string Scripts,
    string Speech)
{
    /// <summary>The one folder everything of Cueline's lives in, beside <c>cueline.json</c>.</summary>
    public const string FolderName = ".cueline";

    /// <summary>Where finished films go, relative to the root of the repository, when nobody says.</summary>
    public const string DefaultFilms = "artifacts/films";

    /// <summary>The cache, relative to the project, when nobody says.</summary>
    public const string DefaultCache = ".cueline/cache";

    /// <summary>The assets, relative to the project, when nobody says.</summary>
    public const string DefaultAssets = ".cueline/assets";

    /// <summary>The scripts, relative to the project, when nobody says.</summary>
    public const string DefaultScripts = ".cueline/scripts";

    /// <summary>The folder under the cache that holds each story's working files.</summary>
    public const string WorkFolderName = "work";

    /// <summary>The folder under the cache that holds spoken clips, unless <c>cacheDirectory</c> moves them.</summary>
    public const string SpeechFolderName = "speech";

    /// <summary>The folder under the cache for files that live for one command.</summary>
    public const string TemporaryFolderName = "tmp";

    /// <summary>
    /// The file that marks a cache folder as Cueline's own: the standard cache directory tag
    /// (https://bford.info/cachedir/), which backup tools also honour. Only a folder that carries it
    /// is ever pruned.
    /// </summary>
    public const string CacheTagFileName = "CACHEDIR.TAG";

    /// <summary>The first line every cache directory tag starts with, by the standard.</summary>
    public const string CacheTagSignature = "Signature: 8a477f597d28d172789f06886806bc55";

    /// <summary>
    /// Whether the cache folder carries Cueline's tag — that is, whether Cueline made it. A folder
    /// somebody pointed <c>paths.cache</c> at that already held their own files never gets one, and is
    /// never pruned.
    /// </summary>
    public bool CacheIsOwn
    {
        get
        {
            var tag = Path.Combine(Cache, CacheTagFileName);

            try
            {
                return File.Exists(tag)
                    && File.ReadLines(tag).FirstOrDefault()?.StartsWith(CacheTagSignature, StringComparison.Ordinal) == true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Makes the cache folder, and when Cueline is the one making it — it was not there, or was
    /// empty — marks it as Cueline's own: a <c>.gitignore</c> that ignores everything in it (so a
    /// project that never ran <c>cueline init</c> still commits none of it) and a
    /// <c>CACHEDIR.TAG</c>. A folder that already held somebody's files is left unmarked.
    /// </summary>
    /// <returns>Whether the folder is Cueline's own after the call.</returns>
    public bool EnsureCache()
    {
        var fresh = !Directory.Exists(Cache) || !Directory.EnumerateFileSystemEntries(Cache).Any();

        Directory.CreateDirectory(Cache);

        if (fresh)
        {
            File.WriteAllText(
                Path.Combine(Cache, ".gitignore"),
                "# Everything here is made again whenever it is needed. Written by Cueline.\n*\n");
            File.WriteAllText(
                Path.Combine(Cache, CacheTagFileName),
                CacheTagSignature + "\n# This folder is Cueline's cache: working files, spoken clips, temporary files.\n" +
                "# Everything in it can be made again. See https://bford.info/cachedir/\n");
        }

        return CacheIsOwn;
    }

    /// <summary>Where each story's working files are kept, a folder per story below it.</summary>
    public string Work => Path.Combine(Cache, WorkFolderName);

    /// <summary>Where files that live for one command are made, so none of them is left in the system's own.</summary>
    public string Temporary => Path.Combine(Cache, TemporaryFolderName);

    /// <summary>
    /// Whether the spoken clips are kept inside the project's own cache. When they are not, they
    /// were put somewhere shared on purpose and pruning leaves them alone.
    /// </summary>
    public bool SpeechIsOwn => IsInside(Speech, Cache);

    /// <summary>One story's working folder.</summary>
    /// <exception cref="ArgumentException">The slug is not one folder's name.</exception>
    public string WorkFor(string slug)
    {
        OneFolder(slug);

        return Path.Combine(Work, slug);
    }

    /// <summary>One finished film's folder: <c>&lt;films&gt;/&lt;slug&gt;/&lt;language&gt;</c>.</summary>
    /// <exception cref="ArgumentException">The slug or the language is not one folder's name.</exception>
    public string FilmFor(string slug, string language)
    {
        OneFolder(slug);
        OneFolder(language);

        return Path.Combine(Films, slug, language);
    }

    /// <summary>
    /// Refuses a name that would lead out of the folder it is put in: a rooted path, a path with a
    /// separator, <c>.</c> or <c>..</c>. A slug comes from an attribute, from what a test command lists or
    /// from the command line, and these folders are written, mapped into a sandbox and deleted.
    /// </summary>
    private static void OneFolder(string name, [CallerArgumentExpression(nameof(name))] string? parameter = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name, parameter);

        if (!IsOneFolder(name))
            throw new ArgumentException($"'{name}' is not the name of one folder.", parameter);
    }

    /// <summary>
    /// Whether <paramref name="name"/> names one folder inside the one it is put in: not empty, not a
    /// rooted path, no separator, not <c>.</c> or <c>..</c>.
    /// </summary>
    internal static bool IsOneFolder(string? name)
        => !string.IsNullOrWhiteSpace(name)
            && name is not ("." or "..")
            && name.IndexOfAny(['/', '\\']) < 0
            && !Path.IsPathRooted(name);

    /// <summary>
    /// Replaces <c>{root}</c>, <c>{scripts}</c>, <c>{assets}</c> and <c>{cache}</c> with the folders
    /// they name. Anything else is left exactly as it was.
    /// </summary>
    public string Expand(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value
            .Replace("{root}", Root, StringComparison.Ordinal)
            .Replace("{scripts}", Scripts, StringComparison.Ordinal)
            .Replace("{assets}", Assets, StringComparison.Ordinal)
            .Replace("{cache}", Cache, StringComparison.Ordinal);
    }

    /// <summary>
    /// A path a setting names — a watermark, a title card's page — with its folders expanded (see
    /// <see cref="Expand"/>) and resolved against the project. <c>"{assets}/logo.png"</c> and
    /// <c>".cueline/assets/logo.png"</c> name the same file; an absolute path stays as it is.
    /// </summary>
    public string Resolve(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return path.Length == 0 ? Root : Path.GetFullPath(Native(Expand(path)), Root);
    }

    /// <summary>
    /// A file a story names — an inset's picture, a clip — found the way a story means it: a bare or
    /// relative name in the assets folder, where boards, slides and animations live; anything with
    /// a folder placeholder (<c>{assets}</c>, <c>{root}</c>) or an absolute path as it says.
    /// <para>
    /// Different from <see cref="Resolve(string)"/>, which reads relative paths against the project: a setting
    /// in <c>cueline.json</c> sits beside the project, while a story names its pictures the way an
    /// assistant that made them for it would put them — straight into the assets folder.
    /// </para>
    /// </summary>
    public string Asset(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return path.Contains('{', StringComparison.Ordinal) || Path.IsPathRooted(path)
            ? Resolve(path)
            : Path.GetFullPath(Native(path), Assets);
    }

    /// <summary>
    /// The folders of a project that has no <c>cueline.json</c> yet, or whose file says nothing about them.
    /// </summary>
    public static ProjectPaths Defaults(string root) => For(root, new ProjectConfig());

    /// <summary>
    /// The folders a project's configuration names, each resolved against the project.
    /// <para>
    /// Against the project and never against wherever the command was typed: the same command run
    /// from one folder up has to find the same cache, or it pays to say everything a second time.
    /// </para>
    /// </summary>
    /// <exception cref="ProjectConfigException">A path is blank, malformed, or puts the cache where pruning it would do harm.</exception>
    public static ProjectPaths For(string root, ProjectConfig config)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(config);

        root = Path.GetFullPath(root);

        var paths = config.Paths ?? new PathsEntry();

        var films = paths.Films is null
            ? Path.Combine(RepositoryOf(root), Native(DefaultFilms))
            : Resolve("paths.films", paths.Films, root);

        var cache = Resolve("paths.cache", paths.Cache ?? DefaultCache, root);
        var assets = Resolve("paths.assets", paths.Assets ?? DefaultAssets, root);
        var scripts = Resolve("paths.scripts", paths.Scripts ?? DefaultScripts, root);

        var speech = config.CacheDirectory is null
            ? Path.Combine(cache, SpeechFolderName)
            : Resolve("cacheDirectory", config.CacheDirectory, root);

        CheckOverlaps(root, films, cache, assets, scripts, speech, config);
        CheckRetention(config.Cache);

        return new ProjectPaths(root, films, cache, assets, scripts, speech);
    }

    /// <summary>
    /// Refuses folders the cache's pruning would harm: the cache over the project, or films, assets,
    /// scripts or spoken clips inside what is pruned.
    /// </summary>
    private static void CheckOverlaps(
        string root, string films, string cache, string assets, string scripts, string speech, ProjectConfig config)
    {
        // The cache is pruned, so it must not hold anything that cannot be made again.
        if (IsAtOrInside(root, cache))
            throw new ProjectConfigException(
                $"\"paths.cache\" is \"{config.Paths?.Cache}\" in cueline.json, which is the project itself or a folder " +
                $"above it. The cache is pruned of old files, so it has to be a folder of its own — leave " +
                $"it out for \"{DefaultCache}\".");

        if (IsAtOrInside(films, cache))
            throw new ProjectConfigException(
                $"\"paths.films\" is inside \"paths.cache\" in cueline.json. The cache is pruned of old " +
                "files and finished films are not something to lose that way — keep them apart.");

        foreach (var (key, folder) in new[] { ("paths.assets", assets), ("paths.scripts", scripts) })
        {
            if (IsAtOrInside(folder, cache))
                throw new ProjectConfigException(
                    $"\"{key}\" is inside \"paths.cache\" in cueline.json. The cache is never committed and " +
                    "is pruned of old files; what stories use has to live outside it.");
        }

        // Story folders and temporary files are deleted wholesale; clips kept among them would go too.
        foreach (var (name, folder) in new[]
        {
            (WorkFolderName, Path.Combine(cache, WorkFolderName)),
            (TemporaryFolderName, Path.Combine(cache, TemporaryFolderName)),
        })
        {
            if (IsAtOrInside(speech, folder))
                throw new ProjectConfigException(
                    $"\"cacheDirectory\" is \"{config.CacheDirectory}\" in cueline.json, which is inside the cache's " +
                    $"{name}/ folder. That folder is emptied as a whole when it is pruned, and the spoken clips " +
                    "would go with it — keep them in a folder of their own, or leave the setting out.");
        }
    }

    /// <summary>A negative number of days is a typo, not a setting.</summary>
    private static void CheckRetention(CacheEntry? cache)
    {
        if (cache is { RetentionDays: < 0 } retention)
            throw new ProjectConfigException(
                $"\"cache.retentionDays\" is {retention.RetentionDays} in cueline.json. Say how many days " +
                $"unused files are kept ({CacheEntry.DefaultRetentionDays} when left out), or 0 to keep them for ever.");
    }

    /// <summary>Whether <paramref name="path"/> is <paramref name="folder"/> or lies somewhere below it.</summary>
    private static bool IsAtOrInside(string path, string folder) => SamePlace(path, folder) || IsInside(path, folder);

    /// <summary>
    /// The root of the repository a project sits in, or the project itself when it is in none. A
    /// worktree or a submodule marks its root with a <c>.git</c> file rather than a folder.
    /// </summary>
    public static string RepositoryOf(string project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(project);

        for (var at = new DirectoryInfo(Path.GetFullPath(project)); at is not null; at = at.Parent)
        {
            var marker = Path.Combine(at.FullName, ".git");

            if (Directory.Exists(marker) || File.Exists(marker))
                return at.FullName;
        }

        return Path.GetFullPath(project);
    }

    /// <summary>Whether <paramref name="path"/> lies somewhere below <paramref name="folder"/>.</summary>
    public static bool IsInside(string path, string folder)
    {
        var relative = Path.GetRelativePath(Trimmed(folder), Trimmed(path));

        return relative != "."
            && relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
    }

    /// <summary>How this machine compares paths: ignoring case on Windows, exactly elsewhere.</summary>
    internal static StringComparison PathComparison
        => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>Whether <paramref name="a"/> and <paramref name="b"/> are the same place, however each is written.</summary>
    internal static bool SamePlace(string a, string b)
        => string.Equals(Trimmed(a), Trimmed(b), PathComparison);

    private static string Trimmed(string path)
        => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static string Resolve(string key, string value, string root)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ProjectConfigException(
                $"\"{key}\" is empty in cueline.json. Name a folder, relative to the project or absolute, " +
                "or leave the setting out for the default.");

        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(Native(value.Trim()), root));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ProjectConfigException(
                $"\"{key}\" is \"{value}\" in cueline.json, which is not a folder this machine can use: {ex.Message}", ex);
        }
    }

    private static string Native(string path) => path.Replace('/', Path.DirectorySeparatorChar);
}

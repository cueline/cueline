using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// Finds the folder a project is rooted at, by looking for its configuration file.
/// <para>
/// Needed because the two halves of a run start from different places. The command line runs where
/// someone typed it; a test runs from its own build output, several folders deeper. Both have to
/// arrive at the same place to leave artifacts for each other, and walking up to the configuration
/// file is how they agree without either being told.
/// </para>
/// </summary>
public static class ProjectRoot
{
    /// <summary>Name of the file that marks a project's root.</summary>
    public const string MarkerFileName = ProjectConfig.FileName;

    /// <summary>
    /// Walks up from a folder until it finds the configuration file, or <c>null</c> when there is
    /// none above it.
    /// </summary>
    public static string? Find(string from)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(from);

        for (var at = new DirectoryInfo(Path.GetFullPath(from)); at is not null; at = at.Parent)
        {
            if (File.Exists(Path.Combine(at.FullName, MarkerFileName)))
                return at.FullName;
        }

        return null;
    }

    /// <summary>
    /// Every folder of the project found by walking up from <paramref name="from"/>, as its
    /// configuration names them. A folder with no project above it is treated as one with nothing
    /// configured, rooted where it is.
    /// <para>
    /// Read from the file as it stands, with no line or story laid over it: the cache — and the
    /// working folders in it, where the test and the command line meet — is one setting for the whole
    /// project, which a line or a <c>[CuelineSetting]</c> cannot move.
    /// </para>
    /// </summary>
    internal static ProjectPaths PathsFrom(string from)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(from);

        var root = Find(from) ?? Path.GetFullPath(from);

        return ProjectPaths.For(root, ProjectConfig.Load(root));
    }

    /// <summary>
    /// The settings one story is recorded with, found by walking up from <paramref name="from"/>:
    /// <c>cueline.json</c>, then the story's line, then its <c>[CuelineSetting]</c>s — the same layers
    /// the command line lays when it says and cuts the story's film (see <see cref="ConfigLayers"/>).
    /// <para>
    /// Never a variant: a variant is cut from a recording that already exists. And the same whether
    /// the test was started by <c>cueline render</c> or from an IDE, because nothing here is told
    /// anything — the story's attributes and the file above the test are all it reads. A folder with no
    /// project above it has nothing configured, and only the story's own settings apply.
    /// </para>
    /// </summary>
    /// <param name="story">The class the story is read from.</param>
    /// <param name="from">Where to look for the project, usually the test's own folder.</param>
    /// <exception cref="CuelineException">The story sets a setting it may not, or sets one twice.</exception>
    /// <exception cref="ProjectConfigException">
    /// The file is not valid JSON, the story names a line there is not, or the line changes a setting a line may not.
    /// </exception>
    internal static ProjectConfig ConfigFor(Type story, string from)
    {
        ArgumentNullException.ThrowIfNull(story);
        ArgumentException.ThrowIfNullOrWhiteSpace(from);

        var scope = StoryReader.ScopeOf(story);
        var root = Find(from) ?? Path.GetFullPath(from);

        return ProjectConfig.LoadFor(root, scope);
    }

    /// <summary>
    /// Where one story's working files belong, found by walking up from wherever the caller is
    /// running: <c>.cueline/cache/work/&lt;slug&gt;</c> under the project. Falls back to the starting
    /// folder so a project without configuration still works — it simply keeps its working files
    /// next to itself.
    /// </summary>
    public static string ArtifactsFor(string slug, string from)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);

        return PathsFrom(from).WorkFor(slug);
    }

    /// <summary>
    /// The root of the repository a project sits in, or the project itself when it is in none. A
    /// worktree or a submodule marks its root with a <c>.git</c> file rather than a folder.
    /// </summary>
    public static string RepositoryOf(string project) => ProjectPaths.RepositoryOf(project);

    /// <summary>
    /// Where one finished film lives: <c>artifacts/films/&lt;slug&gt;/&lt;language&gt;</c> at the root of
    /// the repository, the same in every project however deep the tests sit — or under
    /// <c>"paths.films"</c> when the project names a folder of its own. That is the default layout;
    /// a film named by <c>"paths.film"</c> is placed by <see cref="Cueline.Artifacts.FilmFiles"/>.
    /// </summary>
    public static string FilmFolderFor(string slug, string language, string project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        return PathsFrom(project).FilmFor(slug, language);
    }

    /// <summary>
    /// What a film and its subtitles are called, without the extension: <c>&lt;slug&gt;-&lt;language&gt;</c>.
    /// Named after the story and never with one word for all of them, so films gathered in one folder
    /// keep apart, and each language of a story with them.
    /// </summary>
    public static string FilmNameFor(string slug, string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        return $"{slug}-{language}";
    }

    /// <summary>
    /// Empties the folder a film is about to be cut into, so it never keeps the frames of an earlier
    /// recording: a new one may have fewer. The default layout only: a film named by
    /// <c>"paths.film"</c> is cleared by <see cref="Cueline.Artifacts.FilmFiles.Clear"/>.
    /// </summary>
    /// <returns>The folder, which no longer exists until the cut writes to it.</returns>
    internal static string ClearFilmFolder(string slug, string language, string project)
    {
        var folder = FilmFolderFor(slug, language, project);

        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);

        return folder;
    }
}

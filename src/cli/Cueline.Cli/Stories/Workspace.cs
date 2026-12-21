using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

/// <summary>
/// The project a story belongs to, found from the story itself.
/// <para>
/// Both halves of a run leave files for the other, so both have to agree on where. Agreement comes
/// from walking up to the configuration file — <b>from the assembly, not from wherever someone
/// happened to type the command</b>. A test does the same walk from its own build output, so the
/// two meet whether the command was run from the project folder or from three levels above it.
/// </para>
/// <para>
/// A project whose stories are not in a .NET assembly has none to walk up from. Its workspace is found
/// from the folder the command was run in instead (<see cref="ForProject"/>), and its stories are
/// played through the command in <c>"test"</c> — see <see cref="ContractRunner"/>.
/// </para>
/// </summary>
internal sealed record Workspace(
    string Root, ProjectConfig Config, ProjectPaths Paths, StoryAssembly? Opened, string? AssemblyFile)
{
    /// <summary>
    /// The project above <paramref name="from"/>, for stories played through <c>"test.command"</c> —
    /// no assembly, so no .NET needed to find or read them.
    /// </summary>
    public static Workspace ForProject(string from)
    {
        var root = ProjectRoot.Find(from)
            ?? throw new RenderException(
                $"There is no {ProjectConfig.FileName} in '{Path.GetFullPath(from)}' or above it. Without an assembly, " +
                "'cueline render <slug>' plays the stories through \"test.command\" in cueline.json, so run it inside the project.");
        var config = ProjectConfig.Load(root);

        if (string.IsNullOrWhiteSpace(config.Test.Command))
            throw new RenderException(
                $"'{Path.Combine(root, ProjectConfig.FileName)}' has no \"test\": {{ \"command\": ... }}, so there is no way to play a " +
                "story without an assembly. Name the command that runs your tests (\"npx playwright test -g {story}\", " +
                "\"pytest -k {story}\"), or give 'cueline render' the built .NET assembly: cueline render <assembly> <slug>.");

        var paths = ProjectPaths.For(root, config);

        paths.EnsureCache();

        return new Workspace(root, config, paths, null, null);
    }

    /// <summary>Whether this project's stories are played through <c>"test.command"</c> rather than an assembly.</summary>
    public bool IsContract => Opened is null;

    /// <summary>The story assembly. Only a command given one asks.</summary>
    public StoryAssembly Assembly => Opened
        ?? throw new RenderException("This command needs the built .NET assembly the stories are in: cueline <command> <assembly> ...");

    /// <summary>Where the story assembly is. Only a command given one asks.</summary>
    public string AssemblyPath => AssemblyFile
        ?? throw new RenderException("This command needs the built .NET assembly the stories are in: cueline <command> <assembly> ...");

    /// <summary>Opens the assembly and works out which project it belongs to.</summary>
    public static Workspace For(string assemblyPath)
    {
        var full = Path.GetFullPath(assemblyPath);
        var root = ProjectRoot.Find(Path.GetDirectoryName(full)!) ?? Directory.GetCurrentDirectory();
        var config = ProjectConfig.Load(root);
        var paths = ProjectPaths.For(root, config);

        // Every command that opens a workspace writes into the cache, so it is made — and marked
        // as Cueline's own when Cueline is the one making it — before anything else touches it.
        paths.EnsureCache();

        return new Workspace(root, config, paths, StoryAssembly.Open(full), full);
    }

    /// <summary>
    /// The settings one story's film is made with: <see cref="Config"/> with the story's line, its
    /// <c>[CuelineSetting]</c>s and the variant being cut laid over it — the same layers the test laid
    /// when it recorded, read from what it wrote into <c>steps.json</c>. See <see cref="ConfigLayers"/>.
    /// </summary>
    /// <param name="story">The story, as <c>steps.json</c> carries it.</param>
    /// <param name="variant">The variant being cut, or <c>null</c> for the film itself.</param>
    public ProjectConfig ConfigFor(StepsDocument story, string? variant = null)
    {
        ArgumentNullException.ThrowIfNull(story);

        return ConfigFor(new ConfigScope(story.Line, story.Settings, variant));
    }

    /// <summary>The settings for a film made in <paramref name="scope"/>; <see cref="Config"/> itself when nothing is laid over it.</summary>
    public ProjectConfig ConfigFor(ConfigScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        return scope == ConfigScope.None && Config.Lines.Count == 0
            ? Config
            : ProjectConfig.LoadFor(Root, scope);
    }

    /// <summary>Where one story's working files live.</summary>
    public string ArtifactsFor(string slug) => Paths.WorkFor(slug);

    /// <summary>
    /// Every story of the project, with its order and line: read from the assembly, or — for stories
    /// played through <c>"test.command"</c> — asked of the tests on a listing run. Asked once per
    /// command: a listing run is the project's whole test command, and the answer does not change.
    /// </summary>
    public Task<IReadOnlyList<StoryEntry>> StoriesAsync() => _listed ??= ListAsync();

    private Task<IReadOnlyList<StoryEntry>>? _listed;

    private async Task<IReadOnlyList<StoryEntry>> ListAsync()
    {
        if (IsContract)
            return (await ContractRunner.ListAsync(this)).Stories;

        return [.. Assembly.Stories().Values.Select(f => new StoryEntry(f.Story.Slug, f.Story.Order, Line: f.Story.Line))];
    }

    /// <summary>
    /// The <c>{number}</c> one film is named with: the story's place in its line (see
    /// <see cref="StoryNumbering"/>) when <c>"paths.film"</c> in <paramref name="config"/> names films
    /// by number, and <c>null</c> otherwise — the stories are only counted when the name needs it.
    /// </summary>
    /// <param name="slug">The story.</param>
    /// <param name="config">The settings the story's film is made with.</param>
    public async Task<string?> NumberForAsync(string slug, ProjectConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (!FilmFiles.Numbers(config.Paths.Film))
            return null;

        return StoryNumbering.Of(slug, await StoriesAsync(), Config.Lines);
    }

    /// <summary>
    /// Every story in the assembly as the project sees it: with the defaults <c>"meta"</c> declares for
    /// its line filled in, so <c>steps.json</c> — and whatever publishes the films — carries them.
    /// </summary>
    public IReadOnlyDictionary<string, FoundStory> Stories() => Assembly.Stories(Config);

    /// <summary>Finds a story by what it publishes as, or says what this assembly does have.</summary>
    public FoundStory Story(string slug)
    {
        var stories = Stories();

        return stories.TryGetValue(slug, out var found)
            ? found
            : throw new RenderException(
                $"No story publishes as '{slug}'. This assembly has: {string.Join(", ", stories.Keys.Order())}.");
    }
}

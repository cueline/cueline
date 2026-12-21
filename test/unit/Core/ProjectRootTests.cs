using Cueline.Artifacts;

namespace Cueline.Tests;

public sealed class ProjectRootTests : IDisposable
{
    private readonly TempFolder root = new();

    /// <summary>
    /// The command line runs where somebody typed it; a test runs from its own build output,
    /// several folders deeper. Both have to arrive at the same place to leave artifacts for each
    /// other.
    /// </summary>
    [Fact]
    public void Finds_the_root_from_deep_inside_a_build_folder()
    {
        var deep = Path.Combine(root, "bin", "Debug", "net10.0");

        Directory.CreateDirectory(deep);
        File.WriteAllText(Path.Combine(root, ProjectRoot.MarkerFileName), "{}");

        Assert.Equal(root, ProjectRoot.Find(deep));
    }

    /// <summary>
    /// Every project publishes to the same place, however deep its tests sit: the root of the
    /// repository, not the folder of the test project.
    /// </summary>
    [Fact]
    public void Keeps_films_at_the_root_of_the_repository()
    {
        var project = Path.Combine(root, "test", "Ui", "Films");

        Directory.CreateDirectory(project);
        Directory.CreateDirectory(Path.Combine(root, ".git"));

        Assert.Equal(
            Path.Combine(root, "artifacts", "films", "a-story", "en"),
            ProjectRoot.FilmFolderFor("a-story", "en", project));
    }

    /// <summary>A worktree marks its root with a file, and that is the root all the same.</summary>
    [Fact]
    public void Recognises_a_worktree_as_a_repository()
    {
        var project = Path.Combine(root, "films");

        Directory.CreateDirectory(project);
        File.WriteAllText(Path.Combine(root, ".git"), "gitdir: elsewhere");

        Assert.Equal(root, ProjectRoot.RepositoryOf(project));
    }

    [Fact]
    public void Keeps_films_beside_the_project_when_there_is_no_repository()
    {
        // Under the system's temporary folder, so nothing above it is a repository.
        Directory.CreateDirectory(root);

        Assert.Equal(root, ProjectRoot.RepositoryOf(root));
    }

    /// <summary>A second recording leaves nothing of the first: its frames may be fewer.</summary>
    [Fact]
    public void Cutting_again_leaves_nothing_of_the_last_film()
    {
        var old = ProjectRoot.FilmFolderFor("a-story", "en", root);

        Directory.CreateDirectory(Path.Combine(old, "frames"));
        File.WriteAllText(Path.Combine(old, "frames", "step-99.png"), "old");

        Assert.Equal(old, ProjectRoot.ClearFilmFolder("a-story", "en", root));
        Assert.False(Directory.Exists(old));
    }

    /// <summary>The other language of the story is another film, and stays.</summary>
    [Fact]
    public void Cutting_one_language_leaves_the_other_alone()
    {
        var other = ProjectRoot.FilmFolderFor("a-story", "pl", root);

        Directory.CreateDirectory(other);
        ProjectRoot.ClearFilmFolder("a-story", "en", root);

        Assert.True(Directory.Exists(other));
    }

    /// <summary>Gathered in one folder, no two films may share a name.</summary>
    [Fact]
    public void A_film_is_named_after_its_story_and_language()
        => Assert.Equal("a-story-pl", ProjectRoot.FilmNameFor("a-story", "pl"));

    [Fact]
    public void Says_so_when_there_is_no_project_above()
    {
        Directory.CreateDirectory(root);

        Assert.Null(ProjectRoot.Find(root));
    }

    /// <summary>A project that never wrote configuration still works; it just keeps artifacts local.</summary>
    [Fact]
    public void Falls_back_to_where_it_started()
    {
        Directory.CreateDirectory(root);

        Assert.StartsWith(root, ProjectRoot.ArtifactsFor("a-story", root));
        Assert.EndsWith("a-story", ProjectRoot.ArtifactsFor("a-story", root));
    }

    [Fact]
    public void Reads_nothing_when_nothing_has_been_spoken_yet()
    {
        Directory.CreateDirectory(root);

        Assert.Null(VoiceFile.TryReadDurations(root));
    }

    /// <summary>
    /// One recording serves every language, so what comes back is the longest of them — never one
    /// language's own.
    /// </summary>
    [Fact]
    public void Reads_how_long_each_step_has_to_hold()
    {
        Directory.CreateDirectory(root);

        Json.Write(
            new VoiceDocument(
                Json.FormatVersion,
                "a-story",
                new Dictionary<string, VoiceLanguage>(),
                new Dictionary<string, int> { ["1"] = 4674, ["2"] = 1874 }),
            root,
            VoiceFile.FileName);

        var durations = VoiceFile.TryReadDurations(root);

        Assert.NotNull(durations);
        Assert.Equal(4674, durations[1]);
        Assert.Equal(1874, durations[2]);
    }

    public void Dispose() => root.Dispose();
}

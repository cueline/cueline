using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

public sealed class ProjectPathsTests : IDisposable
{
    private readonly TempFolder root = new();

    /// <summary>
    /// Why: the layout is one folder, .cueline, beside cueline.json — scripts, assets and the
    /// cache in it — and finished films in artifacts/films at the root of the repository, as before.
    /// A project that says nothing must get exactly that.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_everything_in_one_cueline_folder_and_films_at_the_repository_root()
    {
        var project = Path.Combine(root, "test", "Films");

        Directory.CreateDirectory(project);
        Directory.CreateDirectory(Path.Combine(root, ".git"));

        var paths = ProjectPaths.Defaults(project);

        Assert.Equal(Path.Combine(root, "artifacts", "films"), paths.Films);
        Assert.Equal(Path.Combine(project, ".cueline", "cache"), paths.Cache);
        Assert.Equal(Path.Combine(project, ".cueline", "assets"), paths.Assets);
        Assert.Equal(Path.Combine(project, ".cueline", "scripts"), paths.Scripts);
        Assert.Equal(Path.Combine(project, ".cueline", "cache", "speech"), paths.Speech);
        Assert.Equal(Path.Combine(project, ".cueline", "cache", "work", "a-story"), paths.WorkFor("a-story"));
        Assert.Equal(Path.Combine(project, ".cueline", "cache", "tmp"), paths.Temporary);
        Assert.True(paths.SpeechIsOwn);
    }

    /// <summary>
    /// Why: "paths" in cueline.json is relative to the project — the folder cueline.json is in — and
    /// never to wherever the command was typed, or the same command from one folder up finds another
    /// cache. Absolute paths have to keep working as they are.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Resolves_configured_folders_against_the_project_and_keeps_absolute_ones()
    {
        var shared = Path.Combine(root, "elsewhere", "films");
        var config = new ProjectConfig
        {
            Paths = new PathsEntry { Films = shared, Cache = "build/cache", Assets = "../brand", Scripts = "tools" },
        };

        var project = Path.Combine(root, "project");
        var paths = ProjectPaths.For(project, config);

        Assert.Equal(shared, paths.Films);
        Assert.Equal(Path.Combine(project, "build", "cache"), paths.Cache);
        Assert.Equal(Path.Combine(root, "brand"), paths.Assets);
        Assert.Equal(Path.Combine(project, "tools"), paths.Scripts);
        Assert.Equal(Path.Combine(project, "build", "cache", "speech"), paths.Speech);
    }

    /// <summary>
    /// Why: "cacheDirectory" is how a team shares one speech cache, and it must keep working. A cache
    /// shared outside the project's own is somebody else's too, so it is marked as not ours — which is
    /// what keeps pruning away from it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Honours_an_explicit_speech_cache_and_marks_a_shared_one_as_not_its_own()
    {
        var project = Path.Combine(root, "project");
        var paths = ProjectPaths.For(project, new ProjectConfig { CacheDirectory = "../team-speech" });

        Assert.Equal(Path.Combine(root, "team-speech"), paths.Speech);
        Assert.False(paths.SpeechIsOwn);
    }

    /// <summary>
    /// Why: a wrong path must stop the run with the setting named and what it may be, not crash with
    /// a stack trace and not quietly write somewhere else. The cache is pruned, so it may not be the
    /// project itself or a folder above it, and it may not hold films, assets or scripts — anything
    /// else would let housekeeping delete work that cannot be made again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("", null, null, null, "paths.cache")]
    [InlineData(".", null, null, null, "paths.cache")]
    [InlineData("..", null, null, null, "paths.cache")]
    [InlineData("cache", "cache/films", null, null, "paths.films")]
    [InlineData("cache", null, "cache/assets", null, "paths.assets")]
    [InlineData("cache", null, null, "cache", "paths.scripts")]
    [InlineData(null, "   ", null, null, "paths.films")]
    public void Refuses_paths_that_cannot_mean_anything_or_would_be_pruned(
        string? cache, string? films, string? assets, string? scripts, string named)
    {
        var config = new ProjectConfig
        {
            Paths = new PathsEntry { Cache = cache, Films = films, Assets = assets, Scripts = scripts },
        };

        var error = Assert.Throws<ProjectConfigException>(() => ProjectPaths.For(Path.Combine(root, "project"), config));

        Assert.Contains($"\"{named}\"", error.Message);
        Assert.Contains("cueline.json", error.Message);
    }

    /// <summary>
    /// Why: story folders and the temporary folder are deleted wholesale when pruned. Spoken clips
    /// kept inside either — "cacheDirectory" pointed into work/ or tmp/ — would be deleted with them,
    /// and paid for again; such a setting must stop the run with the key named.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(".cueline/cache/work")]
    [InlineData(".cueline/cache/work/a-story/speech")]
    [InlineData(".cueline/cache/tmp")]
    [InlineData(".cueline/cache/tmp/speech")]
    public void Refuses_a_speech_cache_inside_the_work_or_temporary_folder(string speech)
    {
        var error = Assert.Throws<ProjectConfigException>(
            () => ProjectPaths.For(Path.Combine(root, "project"), new ProjectConfig { CacheDirectory = speech }));

        Assert.Contains("\"cacheDirectory\"", error.Message);
    }

    /// <summary>
    /// Why: a negative number of days is a typo, not a setting; it must stop the run with the key
    /// named and what it may be, rather than prune everything or nothing without a word.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_a_negative_retention()
    {
        var config = new ProjectConfig { Cache = new CacheEntry { RetentionDays = -1 } };

        var error = Assert.Throws<ProjectConfigException>(() => ProjectPaths.For(root, config));

        Assert.Contains("\"cache.retentionDays\"", error.Message);
    }

    /// <summary>
    /// Why: the new keys are written by hand, with comments, in a file people edit. They must read
    /// back as written — paths, retention — and a file that is not JSON must be reported as a project
    /// problem (ProjectConfigException), which the command line prints as one sentence.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_paths_and_retention_from_cueline_json_and_reports_a_broken_file_plainly()
    {
        Directory.CreateDirectory(root);

        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
            {
              // where things live
              "paths": { "films": "out/films", "scripts": "tools/speech" },
              "cache": { "retentionDays": 14 },
            }
            """);

        var config = ProjectConfig.Load(root);

        Assert.Equal("out/films", config.Paths.Films);
        Assert.Equal("tools/speech", config.Paths.Scripts);
        Assert.Null(config.Paths.Cache);
        Assert.Equal(14, config.Cache.RetentionDays);

        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), "{ \"paths\": ");

        Assert.Throws<ProjectConfigException>(() => ProjectConfig.Load(root));
    }

    /// <summary>
    /// Why: the test that records and the command line that cuts are two processes. The test walks up
    /// from its build output; both have to land in the same working folder, including when
    /// "paths.cache" moves the cache — or the cut finds no recording.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_recording_side_finds_the_working_folder_the_cache_setting_names()
    {
        var deep = Path.Combine(root, "bin", "Debug", "net10.0");

        Directory.CreateDirectory(deep);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """{ "paths": { "cache": "var/cueline" } }""");

        Assert.Equal(Path.Combine(root, "var", "cueline", "work", "a-story"), ProjectRoot.ArtifactsFor("a-story", deep));
    }

    /// <summary>
    /// Why: a setting names a script or a picture through {scripts} and {assets}, or by a path relative
    /// to the project; both must arrive at the same file, and an absolute path must stay as it is.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Expands_folder_tokens_and_resolves_settings_against_the_project()
    {
        var paths = ProjectPaths.Defaults(root);
        var logo = Path.Combine(root, ".cueline", "assets", "logo.png");
        var absolute = Path.Combine(Path.GetTempPath(), "logo.png");

        Assert.Equal(logo, paths.Resolve("{assets}/logo.png"));
        Assert.Equal(logo, paths.Resolve(".cueline/assets/logo.png"));
        Assert.Equal(absolute, paths.Resolve(absolute));
        Assert.Equal(Path.Combine(paths.Scripts, "x.ps1"), Path.GetFullPath(paths.Expand("{scripts}/x.ps1")));
        Assert.Equal("{voice}", paths.Expand("{voice}"));
    }

    /// <summary>
    /// Why: a script named in an engine's arguments must be found relative to the project, not to the
    /// folder the command was typed in — so every engine is started in the project, {scripts} names the
    /// scripts folder, and a command given by a relative path is resolved against the project. A bare
    /// command is still looked up on the PATH, and an absolute one is used as it is.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Starts_engines_in_the_project_with_scripts_found_relative_to_it()
    {
        var config = new ProjectConfig
        {
            Engines = new Dictionary<string, EngineEntry>
            {
                ["azure"] = new("powershell", ["-File", "{scripts}/Invoke-AzureTts.ps1", "-Out", "{out}"], "mp3"),
                ["local"] = new("tools/piper/piper", ["--model", "{voice}"], "wav"),
            },
        };

        var render = config.ForRendering(root);
        var azure = render.EngineFor("azure");
        var local = render.EngineFor("local");

        Assert.Equal(root, azure.WorkingDirectory);
        Assert.Equal("powershell", azure.Command);
        Assert.Equal(
            Path.Combine(root, ".cueline", "scripts", "Invoke-AzureTts.ps1"),
            Path.GetFullPath(azure.Args[1]));
        Assert.Equal("{out}", azure.Args[3]);
        Assert.Equal(Path.Combine(root, "tools", "piper", "piper"), local.Command);
        Assert.Equal(root, render.EngineFor("piper").WorkingDirectory);
        Assert.Equal(Path.Combine(root, ".cueline", "cache", "tmp"), render.TemporaryDirectory);
    }

    /// <summary>
    /// Why: an engine without a command or an extension cannot run; it must stop with the setting
    /// named, not with a null reference deep in the narrator.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_an_engine_with_no_command()
    {
        var config = new ProjectConfig
        {
            Engines = new Dictionary<string, EngineEntry> { ["azure"] = new(" ", [], "mp3") },
        };

        var error = Assert.Throws<ProjectConfigException>(() => config.ForRendering(root));

        Assert.Contains("\"engines.azure.command\"", error.Message);
    }

    public void Dispose() => root.Dispose();
}

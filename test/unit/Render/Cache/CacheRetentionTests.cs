using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

public sealed class CacheRetentionTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 11, 7, 12, 0, 0, DateTimeKind.Utc);

    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static readonly string Clip = new string('a', 64) + "-piper-en_us-amy-medium.onnx-en";

    /// <summary>
    /// Why: "cache.retentionDays" exists so a project's cache does not grow for ever — a clip nobody
    /// has used for the whole period goes, one used recently stays. Only files Cueline itself named
    /// (a SHA-256 key) are touched: anything else somebody left in the folder is not ours to delete.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Prunes_clips_unused_for_longer_than_the_retention_and_nothing_else()
    {
        var paths = Owned(ProjectPaths.Defaults(root));
        var old = Write(paths.Speech, $"{Clip}.wav", Now.AddDays(-31));
        var oldLength = Write(paths.Speech, $"{Clip}.ms", Now.AddDays(-31));
        var fresh = Write(paths.Speech, new string('b', 64) + "-piper-x-en.wav", Now.AddDays(-2));
        var stranger = Write(paths.Speech, "notes.txt", Now.AddDays(-400));

        var removed = CacheRetention.Prune(paths, retentionDays: 30, Now);

        Assert.False(File.Exists(old));
        Assert.False(File.Exists(oldLength));
        Assert.True(File.Exists(fresh));
        Assert.True(File.Exists(stranger));
        Assert.Equal(2, removed.Removed.Files);
    }

    /// <summary>
    /// Why: a story's working folder (steps, voice, recording, timeline) is pruned only when nothing in
    /// it has been touched for the whole period. A folder with one recent file is a story still being
    /// worked on, and deleting half of it would break the next cut.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Prunes_a_story_s_working_folder_only_when_all_of_it_is_stale()
    {
        var paths = Owned(ProjectPaths.Defaults(root));
        var stale = paths.WorkFor("old-story");
        var live = paths.WorkFor("live-story");

        Write(stale, "steps.json", Now.AddDays(-100));
        Write(Path.Combine(stale, "record"), "take-1.webm", Now.AddDays(-100));
        Write(live, "steps.json", Now.AddDays(-100));
        Write(Path.Combine(live, "record"), "take-1.webm", Now.AddDays(-1));

        CacheRetention.Prune(paths, retentionDays: 90, Now);

        Assert.False(Directory.Exists(stale));
        Assert.True(File.Exists(Path.Combine(live, "steps.json")));
    }

    /// <summary>
    /// Why: 0 means keep everything for ever — a project that pays for every sentence may want that.
    /// Temporary files are the exception: nothing is kept there on purpose, and a day-old one was left
    /// by a run that died.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_everything_at_zero_days_except_leftover_temporary_files()
    {
        var paths = Owned(ProjectPaths.Defaults(root));
        var clip = Write(paths.Speech, $"{Clip}.wav", Now.AddDays(-1000));
        var story = Write(paths.WorkFor("a-story"), "steps.json", Now.AddDays(-1000));
        var leftover = Write(paths.Temporary, "cueline-123.wav", Now.AddDays(-2));
        var running = Write(paths.Temporary, "cueline-456.wav", Now.AddMinutes(-5));

        CacheRetention.Prune(paths, retentionDays: 0, Now);

        Assert.True(File.Exists(clip));
        Assert.True(File.Exists(story));
        Assert.False(File.Exists(leftover));
        Assert.True(File.Exists(running));
    }

    /// <summary>
    /// Why: a speech cache moved through "cacheDirectory" to a folder outside the project's cache is
    /// shared — other projects and other machines use it. Pruning must stay inside the project's own
    /// cache folder and never delete from a shared one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Never_prunes_a_shared_speech_cache()
    {
        var paths = Owned(ProjectPaths.For(Path.Combine(root, "project"), new ProjectConfig { CacheDirectory = "../shared" }));
        var clip = Write(paths.Speech, $"{Clip}.wav", Now.AddDays(-1000));

        CacheRetention.Prune(paths, retentionDays: 1, Now);

        Assert.True(File.Exists(clip));
    }

    /// <summary>
    /// Why: retention counts from the last use, not from when a clip was made — a sentence that is in
    /// every film must never expire. So finding a clip marks it as used.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Using_a_clip_marks_it_as_used_so_it_is_not_pruned()
    {
        var folder = Path.Combine(root, "speech");
        var cache = new SpeechCache(folder);
        var source = Write(root, "said.wav", Now);

        cache.Add(Clip, "wav", source, 1200);

        foreach (var file in Directory.GetFiles(folder))
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-200));

        Assert.NotNull(cache.Find(Clip, "wav"));
        Assert.All(
            Directory.GetFiles(folder),
            file => Assert.True(File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-1), file));
    }

    /// <summary>
    /// Why: pruning runs after a command has used the cache, never before. A clip restored from a
    /// backup or a CI cache (actions/cache, a zip, robocopy) carries the date it was archived; the run
    /// that uses it marks it as used, so pruning afterwards keeps it and nothing is paid for twice.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_restored_clip_with_an_old_date_survives_a_run_that_uses_it_and_the_pruning_after()
    {
        var paths = Owned(ProjectPaths.Defaults(Path.Combine(root, "project")));
        var config = new RenderConfig
        {
            Languages = [Language.Parse("en")],
            Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("en")] = new("fake", "amy") },
            CacheDirectory = paths.Speech,
        };
        var engine = new FakeEngine();
        var narrator = new Narrator(config, _ => engine, new FixedProbe());
        var output = paths.WorkFor("a-story");

        await narrator.SpeakAsync(OneLine(), output, TestContext.Current.CancellationToken);

        // As if the cache had been restored from an archive made long ago.
        foreach (var file in Directory.GetFiles(paths.Speech))
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-200));

        await narrator.SpeakAsync(OneLine(), output, TestContext.Current.CancellationToken);
        CacheRetention.Prune(paths, retentionDays: 30, DateTime.UtcNow);

        Assert.Equal(1, engine.Spoken);
        Assert.Equal(2, Directory.GetFiles(paths.Speech).Length);
    }

    /// <summary>
    /// Why: pruning deletes, so it may only ever happen in a folder Cueline made. A cache folder that
    /// lacks Cueline's CACHEDIR.TAG — somebody pointed "paths.cache" at a folder of their own — is
    /// never pruned; the run says so instead. A folder Cueline makes gets the tag and a .gitignore
    /// that ignores everything in it; a folder that already held files gets neither.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Never_prunes_a_cache_folder_cueline_did_not_make()
    {
        var paths = ProjectPaths.Defaults(Path.Combine(root, "project"));
        var clip = Write(paths.Speech, $"{Clip}.wav", Now.AddDays(-1000));

        Assert.False(paths.EnsureCache());

        var report = CacheRetention.Prune(paths, retentionDays: 1, Now);

        Assert.True(File.Exists(clip));
        Assert.Single(report.Warnings);
        Assert.Contains(ProjectPaths.CacheTagFileName, report.Warnings[0]);
        Assert.False(File.Exists(Path.Combine(paths.Cache, ".gitignore")));

        var fresh = ProjectPaths.Defaults(Path.Combine(root, "other"));

        Assert.True(fresh.EnsureCache());
        Assert.Contains("*", File.ReadAllLines(Path.Combine(fresh.Cache, ".gitignore")));
        Assert.StartsWith(ProjectPaths.CacheTagSignature, File.ReadAllText(Path.Combine(fresh.Cache, ProjectPaths.CacheTagFileName)));
    }

    /// <summary>
    /// Why: the temporary folder is pruned whatever the retention, so only files Cueline names there
    /// (cueline-*) may go; anything else somebody put there stays.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Removes_only_cueline_files_from_the_temporary_folder()
    {
        var paths = Owned(ProjectPaths.Defaults(root));
        var ours = Write(paths.Temporary, "cueline-chapters-1.txt", Now.AddDays(-3));
        var theirs = Write(paths.Temporary, "notes.txt", Now.AddDays(-3));

        CacheRetention.Prune(paths, retentionDays: 0, Now);

        Assert.False(File.Exists(ours));
        Assert.True(File.Exists(theirs));
    }

    /// <summary>
    /// Why: a story folder or a speech folder that is a junction or a symbolic link points at files
    /// that live somewhere else — shared, or the user's own. Pruning must never follow a link or delete
    /// through one: linked folders are treated as shared and left alone, and so is their target.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Never_prunes_through_a_junction_or_a_symbolic_link()
    {
        var paths = Owned(ProjectPaths.Defaults(Path.Combine(root, "project")));
        var elsewhere = Path.Combine(root, "elsewhere");
        var target = Write(elsewhere, "steps.json", Now.AddDays(-1000));
        var clips = Path.Combine(root, "clips");
        var clip = Write(clips, $"{Clip}.wav", Now.AddDays(-1000));

        Directory.CreateDirectory(paths.Work);

        if (!Link(paths.WorkFor("linked-story"), elsewhere) || !Link(paths.Speech, clips))
            Assert.Skip("This machine lets this user make neither symbolic links nor junctions.");

        try
        {
            CacheRetention.Prune(paths, retentionDays: 1, Now);

            Assert.True(Directory.Exists(paths.WorkFor("linked-story")));
            Assert.True(File.Exists(target));
            Assert.True(File.Exists(clip));
        }
        finally
        {
            // The links themselves, not what they point at: a recursive delete refuses a junction.
            Directory.Delete(paths.WorkFor("linked-story"));
            Directory.Delete(paths.Speech);
        }
    }

    /// <summary>
    /// Why: a stale story folder is renamed to a tombstone before it is deleted, so it is either all
    /// there or all gone — never a timeline pointing at a deleted recording. A folder with a file held
    /// open cannot be renamed on Windows and must be left whole; a tombstone an earlier pruning could
    /// not finish is removed the next time.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Deletes_a_story_folder_whole_or_not_at_all()
    {
        var paths = Owned(ProjectPaths.Defaults(root));
        var held = paths.WorkFor("held-story");
        var leftover = Path.Combine(paths.Work, ".deleting-old-story-123");

        Write(held, "timeline.json", Now.AddDays(-100));
        var video = Write(Path.Combine(held, "record"), "take-1.webm", Now.AddDays(-100));
        Write(leftover, "steps.json", Now.AddDays(-100));

        using (new FileStream(video, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            CacheRetention.Prune(paths, retentionDays: 30, Now);

            if (OperatingSystem.IsWindows())
            {
                Assert.True(File.Exists(Path.Combine(held, "timeline.json")));
                Assert.True(File.Exists(video));
            }
        }

        Assert.False(Directory.Exists(leftover));

        CacheRetention.Prune(paths, retentionDays: 30, Now);

        Assert.False(Directory.Exists(held));
        Assert.Empty(Directory.EnumerateDirectories(paths.Work));
    }

    private static ProjectPaths Owned(ProjectPaths paths)
    {
        Assert.True(paths.EnsureCache());

        return paths;
    }

    /// <summary>A symbolic link, or on Windows without the right to make one, a junction.</summary>
    private static bool Link(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!OperatingSystem.IsWindows())
                return false;
        }

        using var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe")
        {
            ArgumentList = { "/c", "mklink", "/J", link, target },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        })!;

        mklink.WaitForExit();

        return mklink.ExitCode == 0 && Directory.Exists(link);
    }

    private static StepsDocument OneLine() => new(
        Json.FormatVersion,
        "a-story",
        0,
        0,
        false,
        ["en"],
        new Dictionary<string, string> { ["en"] = "A story" },
        [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new("A story", ["Open the list."]) })]);

    private sealed class FakeEngine : ISpeechEngine
    {
        public int Spoken { get; private set; }

        public string Extension => "wav";

        public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken ct)
        {
            Spoken++;
            File.WriteAllText(outputPath, text);

            return Task.CompletedTask;
        }
    }

    private sealed class FixedProbe : IDurationProbe
    {
        public Task<int> MeasureAsync(string path, CancellationToken ct) => Task.FromResult(1000);
    }

    private static string Write(string folder, string name, DateTime when)
    {
        Directory.CreateDirectory(folder);

        var path = Path.Combine(folder, name);

        File.WriteAllText(path, "x");
        File.SetLastWriteTimeUtc(path, when);

        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}

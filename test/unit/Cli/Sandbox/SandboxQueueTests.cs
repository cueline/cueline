using System.Text;
using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Sandbox;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// A queue recorded in one Windows Sandbox (<c>cueline render --all --isolated</c>), without a
/// Sandbox: the folders and the script for many stories, the per-story signals, the waiting with a
/// fake clock, and what each story comes to. Windows Sandbox is not switched on where these run, and a
/// test that started one would take over the screen of whoever ran it.
/// </summary>
public sealed class SandboxQueueTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public SandboxQueueTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: one Sandbox for a queue still writes only where each story's recording lands: every
    /// queued story's own working folder is shared with write access — one by one, never the work
    /// folder as a whole, which holds every other story — beside the staging folder, and nothing else.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_queue_shares_each_of_its_stories_working_folders_and_no_other()
    {
        var request = Request(stories: [Story("a"), Story("b"), Story("c")]);
        var folders = SandboxPlan.Folders(request);
        var writable = folders.Where(f => !f.ReadOnly).ToList();

        Assert.Equal(4, writable.Count);
        Assert.All(new[] { "a", "b", "c" }, slug =>
            Assert.Single(writable, f => f.HostFolder == request.Paths.WorkFor(slug) && f.SandboxFolder == SandboxFolders.In(SandboxFolders.Work, slug)));
        Assert.Single(writable, f => f.SandboxFolder == SandboxFolders.Staging);
        Assert.DoesNotContain(folders, f => f.HostFolder == Path.GetDirectoryName(request.Paths.WorkFor("a")));
    }

    /// <summary>
    /// Why: the point of one Sandbox for a queue is that the setup happens once. The script installs
    /// and copies once, then plays every story in turn with its own plays; it writes each story's start
    /// and end where this machine reads them, looks for the stop file before each story, runs the
    /// between-stories script only between two of them, and stops after a failure only with
    /// --stop-on-error.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_queue_script_sets_up_once_and_plays_every_story_in_turn()
    {
        var installer = new SandboxInstaller(Path.Combine(root, "app.msi"), "/quiet");
        var script = SandboxBootstrap.Script(Request(
            stories: [Story("first", RunKind.Measure, RunKind.Record), Story("second", RunKind.Record)],
            installers: [installer],
            between: Path.Combine(root, "close.ps1"),
            stopOnError: true));

        Assert.Equal(1, Count(script, @"Install 'C:\Cueline\cache\sandbox\installers\01-app.msi' '/quiet'"));
        Assert.Equal(1, Count(script, "robocopy '"));
        Assert.Contains("@{ Slug = 'first'; Plays = @(", script, StringComparison.Ordinal);
        Assert.Contains("@{ Slug = 'second'; Plays = @(", script, StringComparison.Ordinal);
        Assert.Contains($"Kind = 'measure'; Variable = '{Recording.MeasureVariableName}'; Language = $null; Verb = 'measuring'", script, StringComparison.Ordinal);
        Assert.Contains("$recorded = Play-Queue $queue", script, StringComparison.Ordinal);
        Assert.Contains("$stopOnError = $true", script, StringComparison.Ordinal);
        Assert.Contains($"$stop = Join-Path $staging '{SandboxStaging.Stop}'", script, StringComparison.Ordinal);
        Assert.Contains($"$between = Join-Path $staging '{SandboxStaging.Between}'", script, StringComparison.Ordinal);
        Assert.Contains("if ($n -gt 0) { Between-Stories }", script, StringComparison.Ordinal);
        Assert.Contains("\"$($story.Slug).started\"", script, StringComparison.Ordinal);
        Assert.Contains("Story-Result $story.Slug $code $message $false", script, StringComparison.Ordinal);

        // Installed before the queue plays; one story's failure is its own result, not the script's end.
        Assert.True(script.IndexOf("Install '", StringComparison.Ordinal) < script.IndexOf("$queue = @(", StringComparison.Ordinal));
        Assert.DoesNotContain("Finish $code", script, StringComparison.Ordinal);

        var plain = SandboxBootstrap.Script(Request(stories: [Story("only")]));
        Assert.Contains("$between = $null", plain, StringComparison.Ordinal);
        Assert.Contains("$stopOnError = $false", plain, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: Windows PowerShell 5.1 inside the Sandbox has to read the queue's script as the host wrote
    /// it, functions included; PowerShell's own parser must find nothing wrong (skipped where there is
    /// no PowerShell).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_queue_script_is_valid_powershell()
    {
        var shell = PowerShellSyntax.Shell();

        if (shell is null)
            Assert.Skip("Neither pwsh nor Windows PowerShell is on this machine.");

        var script = Path.Combine(root, "queue.ps1");

        File.WriteAllText(script, SandboxBootstrap.Script(Request(
            stories: [Story("it's", RunKind.Measure, RunKind.Record), Story("b", RunKind.Record)],
            installers: [new SandboxInstaller(Path.Combine(root, "a.msi"), "/quiet")],
            between: Path.Combine(root, "close.ps1"),
            screen: (1368, 816),
            tools: new SandboxTools(Folder("dotnet"), Folder("ffmpeg"), null))), new UTF8Encoding(true));

        var (exitCode, said) = await PowerShellSyntax.ParseAsync(shell, script, TestContext.Current.CancellationToken);

        Assert.True(exitCode == 0, said);
    }

    /// <summary>
    /// Why: the staging folder of a queue holds the folder each story answers in, and the
    /// between-stories script copied in; each story's answer is read as Windows PowerShell writes it,
    /// byte-order mark and all, and one that cannot be read is an error, never success.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_queue_is_staged_and_each_storys_answer_is_read()
    {
        var staging = Path.Combine(root, "cache", SandboxStaging.FolderName);
        var between = Path.Combine(root, "close.ps1");
        File.WriteAllText(between, "Stop-Process -Name App -ErrorAction SilentlyContinue");

        var request = Request(stories: [Story("a")], between: between);
        SandboxStaging.Prepare(staging, request, SandboxPlan.Configuration(request));

        Assert.True(Directory.Exists(Path.Combine(staging, SandboxStaging.Stories)));
        Assert.Equal(File.ReadAllText(between), File.ReadAllText(Path.Combine(staging, SandboxStaging.Between)));
        Assert.False(SandboxStaging.StoryStarted(staging, "a"));
        Assert.Null(SandboxStaging.TryReadStory(staging, "a"));

        File.WriteAllText(Path.Combine(staging, SandboxStaging.Stories, "a.started"), string.Empty);
        File.WriteAllText(
            Path.Combine(staging, SandboxStaging.Stories, "a.json"),
            "\uFEFF{\r\n    \"slug\":  \"a\",\r\n    \"exitCode\":  1,\r\n    \"message\":  \"the recording run finished with exit code 1.\",\r\n    \"skipped\":  false\r\n}");

        Assert.True(SandboxStaging.StoryStarted(staging, "a"));
        Assert.Equal(new SandboxStoryResult("a", 1, "the recording run finished with exit code 1.", false), SandboxStaging.TryReadStory(staging, "a"));

        File.WriteAllText(Path.Combine(staging, SandboxStaging.Stories, "a.json"), "{ not json");
        Assert.Throws<RenderException>(() => SandboxStaging.TryReadStory(staging, "a"));

        SandboxStaging.RequestStop(staging);
        Assert.True(File.Exists(Path.Combine(staging, SandboxStaging.Stop)));
    }

    /// <summary>
    /// Why: the queue end to end: the Sandbox is launched once, each story's result is read as it
    /// comes — a failed one included — with how long it played, the script's own result ends the wait,
    /// and the Sandbox is closed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task One_sandbox_plays_every_story_and_reads_each_result_as_it_comes()
    {
        var staging = Staging();
        var launcher = new FakeLauncher();
        var clock = new FakeClock();

        clock.At(TimeSpan.FromSeconds(5), () => Signal(staging, SandboxStaging.Started));
        clock.At(TimeSpan.FromSeconds(10), () => Started(staging, "a"));
        clock.At(TimeSpan.FromSeconds(70), () => { Ended(staging, "a", 0); Started(staging, "b"); });
        clock.At(TimeSpan.FromSeconds(100), () => { Ended(staging, "b", 1); Started(staging, "c"); });
        clock.At(TimeSpan.FromSeconds(130), () => Ended(staging, "c", 0));
        clock.At(TimeSpan.FromSeconds(131), () => Signal(staging, SandboxStaging.Result, "{\"exitCode\":0,\"message\":\"2 of 3 film(s) recorded\"}"));

        var session = new SandboxSession(launcher, Timeouts(), TextWriter.Null, clock.Now, clock.Delay);
        var run = await session.RunQueueAsync(Configuration(), "x.wsb", staging, ["a", "b", "c"], TimeSpan.FromMinutes(10), () => false);

        Assert.Equal(1, launcher.Launches);
        Assert.True(launcher.Stopped);
        Assert.Null(run.TimedOut);
        Assert.False(run.StopSent);
        Assert.Equal(0, run.Result!.ExitCode);
        Assert.Equal([0, 1, 0], new[] { "a", "b", "c" }.Select(s => run.Stories[s].ExitCode));
        Assert.Equal(TimeSpan.FromSeconds(60), run.Durations["a"]);
    }

    /// <summary>
    /// Why: the STOP file on this machine has to reach the Sandbox, which cannot see the cache: the
    /// host writes the stop file into the staging folder once, as soon as it sees the STOP, and the
    /// Sandbox plays no further story.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_stop_on_this_machine_is_passed_on_to_the_sandbox()
    {
        var staging = Staging();
        var clock = new FakeClock();
        var stopped = false;

        clock.At(TimeSpan.FromSeconds(5), () => Signal(staging, SandboxStaging.Started));
        clock.At(TimeSpan.FromSeconds(6), () => Started(staging, "a"));
        clock.At(TimeSpan.FromSeconds(20), () => stopped = true);
        clock.At(TimeSpan.FromSeconds(30), () =>
        {
            Assert.True(File.Exists(Path.Combine(staging, SandboxStaging.Stop)));
            Ended(staging, "a", 0);
            Ended(staging, "b", -1, skipped: true);
            Signal(staging, SandboxStaging.Result, "{\"exitCode\":0}");
        });

        var session = new SandboxSession(new FakeLauncher(), Timeouts(), TextWriter.Null, clock.Now, clock.Delay);
        var run = await session.RunQueueAsync(Configuration(), "x.wsb", staging, ["a", "b"], TimeSpan.FromMinutes(10), () => stopped);

        Assert.True(run.StopSent);
        Assert.True(run.Stories["b"].Skipped);
    }

    /// <summary>
    /// Why: nothing on this machine can end one play inside the Sandbox, so a story over its time
    /// closes the Sandbox and is named; a Sandbox whose setup never finishes fails the queue with what
    /// to look at, and is closed too. Neither leaves the command waiting for ever.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_story_over_its_time_closes_the_sandbox_and_is_named()
    {
        var staging = Staging();
        var clock = new FakeClock();
        var launcher = new FakeLauncher();

        clock.At(TimeSpan.FromSeconds(5), () => Signal(staging, SandboxStaging.Started));
        clock.At(TimeSpan.FromSeconds(10), () => Started(staging, "a"));
        clock.At(TimeSpan.FromSeconds(40), () => { Ended(staging, "a", 0); Started(staging, "b"); });

        var run = await new SandboxSession(launcher, Timeouts(), TextWriter.Null, clock.Now, clock.Delay)
            .RunQueueAsync(Configuration(), "x.wsb", staging, ["a", "b", "c"], TimeSpan.FromMinutes(2), () => false);

        Assert.Equal("b", run.TimedOut);
        Assert.Null(run.Result);
        Assert.True(launcher.Stopped);
        Assert.Equal(0, run.Stories["a"].ExitCode);
        Assert.False(run.Stories.ContainsKey("c"));

        var neverReady = Staging();
        var setup = new FakeClock();
        var closed = new FakeLauncher();

        setup.At(TimeSpan.FromSeconds(5), () => Signal(neverReady, SandboxStaging.Started));

        var failed = await Assert.ThrowsAsync<RenderException>(() => new SandboxSession(closed, Timeouts(), TextWriter.Null, setup.Now, setup.Delay)
            .RunQueueAsync(Configuration(), "x.wsb", neverReady, ["a"], TimeSpan.FromMinutes(60), () => false));

        Assert.Contains("sandbox.timeoutMinutes", failed.Message, StringComparison.Ordinal);
        Assert.True(closed.Stopped);
    }

    /// <summary>
    /// Why: what one Sandbox said has to come to one outcome per story: recorded only with success and
    /// every file its plays leave; a failed play is that story's failure; a story over its time is
    /// failed with that said; stories the closed Sandbox did not reach go into a new one — or, without
    /// wsb, which alone can close one, are failed with why; after a STOP or --stop-on-error they are
    /// skipped; and when the setup failed every story says what it said.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Each_story_comes_to_one_outcome()
    {
        var staging = Folder("staging");
        var queue = new[] { Story("a"), Story("b"), Story("c"), Story("d") };
        var types = queue.ToDictionary(s => s.Slug, s => $"Shop.{s.Slug}", StringComparer.Ordinal);
        var minute = TimeSpan.FromMinutes(1);

        Directory.CreateDirectory(Path.GetDirectoryName(Evidence("a"))!);
        File.WriteAllText(Evidence("a"), "{}");
        Directory.CreateDirectory(Path.GetDirectoryName(Evidence("d"))!);

        var timedOut = new SandboxQueueRun(
            new Dictionary<string, SandboxStoryResult>
            {
                ["a"] = new("a", 0, "recorded", false),
                ["b"] = new("b", TestRunner.ZeroTestsRan, "the recording run finished with exit code 8.", false),
            },
            new Dictionary<string, TimeSpan> { ["a"] = minute },
            "c",
            null,
            StopSent: false);

        var (done, again) = Isolated.Settle(queue, types, timedOut, stopOnError: false, canRestart: true, minute, staging);

        Assert.True(done[0].Ok);
        Assert.Equal(minute, done[0].Duration);
        Assert.False(done[1].Ok);
        Assert.Contains("No test of 'Shop.b' was found to run", done[1].Reason, StringComparison.Ordinal);
        Assert.Contains("did not finish within 1 minute(s)", done[2].Reason, StringComparison.Ordinal);
        Assert.Equal(["d"], again);
        Assert.Equal(3, done.Count);

        var (cannotRestart, none) = Isolated.Settle(queue, types, timedOut, stopOnError: false, canRestart: false, minute, staging);
        Assert.Empty(none);
        Assert.Contains("without the wsb command line", cannotRestart[3].Reason, StringComparison.Ordinal);

        var (halted, _) = Isolated.Settle(queue, types, timedOut, stopOnError: true, canRestart: true, minute, staging);
        Assert.True(halted[3].Skipped);
        Assert.Equal(Isolated.QueueHalted, halted[3].Reason);

        var (stopped, _) = Isolated.Settle(queue, types, timedOut with { TimedOut = null, StopSent = true }, stopOnError: false, canRestart: true, minute, staging);
        Assert.True(stopped[2].Skipped);
        Assert.Equal(Isolated.QueueStopped, stopped[2].Reason);

        // Said to have recorded, but no file left: not recorded.
        var noFile = new SandboxQueueRun(
            new Dictionary<string, SandboxStoryResult> { ["d"] = new("d", 0, "recorded", false) }, new Dictionary<string, TimeSpan>(), null, new SandboxResult(0, null, null, null), false);
        var (missing, _) = Isolated.Settle([queue[3]], types, noFile, false, true, minute, staging);
        Assert.False(missing[0].Ok);
        Assert.Contains("left no", missing[0].Reason, StringComparison.Ordinal);

        var setupFailed = new SandboxQueueRun(
            new Dictionary<string, SandboxStoryResult>(), new Dictionary<string, TimeSpan>(), null,
            new SandboxResult(1, "The installer app.msi finished with exit code 1603.", null, null), false);
        var (failed, _) = Isolated.Settle(queue, types, setupFailed, false, true, minute, staging);
        Assert.All(failed, f => Assert.Contains("exit code 1603", f.Reason, StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: a queue that needs a second Sandbox (a story over its time closed the first) must not lose
    /// what the first one recorded. When the next Sandbox cannot be had — one still open, the staging
    /// folder locked, a setup that fails — only the stories given to it fail, with why; the stories the
    /// first Sandbox settled keep their outcome, so their recordings are still cut. Nothing escapes as a
    /// crash of the whole queue, and a STOP before a Sandbox skips the rest.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_second_sandbox_that_cannot_start_fails_only_the_stories_left()
    {
        foreach (var refusal in new Exception[]
        {
            new RenderException("A Windows Sandbox is open already, and Windows runs one at a time."),
            new IOException("The process cannot access the file because it is being used by another process."),
        })
        {
            var asked = new List<(IReadOnlyList<string> Slugs, int Attempt)>();

            var films = await Isolated.InTurnAsync(
                ["a", "b", "c"],
                (left, attempt) =>
                {
                    asked.Add((left, attempt));

                    return attempt == 0
                        ? Task.FromResult<(IReadOnlyList<QueuedRecording>, IReadOnlySet<string>)>(
                            ([QueuedRecording.Recorded("a"), QueuedRecording.Fail("b", "did not finish within 1 minute(s)")], new HashSet<string> { "c" }))
                        : throw refusal;
                },
                () => false,
                TextWriter.Null);

            Assert.Equal([0, 1], asked.Select(a => a.Attempt));
            Assert.Equal(["c"], asked[1].Slugs);
            Assert.True(films[0].Ok);
            Assert.Contains("did not finish", films[1].Reason, StringComparison.Ordinal);
            Assert.False(films[2].Ok);
            Assert.False(films[2].Skipped);
            Assert.Equal(refusal.Message, films[2].Reason);
        }

        var stopped = await Isolated.InTurnAsync(
            ["a", "b"],
            (_, _) => throw new InvalidOperationException("no Sandbox should start after a STOP"),
            () => true,
            TextWriter.Null);

        Assert.All(stopped, f => Assert.Equal(Isolated.QueueStopped, f.Reason));
    }

    /// <summary>
    /// Why: the Sandbox a queue has just closed can still be shutting down when the next one is
    /// wanted, and Windows runs one at a time. The queue waits for it to be gone — a bounded wait —
    /// rather than refusing at once and failing every story left.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_next_sandbox_waits_for_the_one_just_closed()
    {
        var closing = new ClosingLauncher(runningFor: 3);
        var waited = TimeSpan.Zero;

        await SandboxSession.WaitUntilClosedAsync(closing, TimeSpan.FromMinutes(2), t => { waited += t; return Task.CompletedTask; });

        Assert.False(await closing.AnyRunningAsync());
        Assert.Equal(TimeSpan.FromSeconds(6), waited);

        var stuck = new ClosingLauncher(runningFor: int.MaxValue);
        var gaveUpAfter = TimeSpan.Zero;

        await SandboxSession.WaitUntilClosedAsync(stuck, TimeSpan.FromSeconds(10), t => { gaveUpAfter += t; return Task.CompletedTask; });

        Assert.Equal(TimeSpan.FromSeconds(10), gaveUpAfter);
        await Assert.ThrowsAsync<RenderException>(() => SandboxSession.RefuseIfOpenAsync(stuck));
    }

    private sealed class ClosingLauncher(int runningFor) : ISandboxLauncher
    {
        private int looks;

        public string Name => "closing";

        public bool CanStop => true;

        public Task<bool> AnyRunningAsync() => Task.FromResult(looks++ < runningFor);

        public Task LaunchAsync(WsbConfiguration configuration, string wsbPath) => Task.CompletedTask;

        public Task KickAsync() => Task.CompletedTask;

        public Task StopAsync() => Task.CompletedTask;
    }

    private static int Count(string text, string part)
    {
        var count = 0;

        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            count++;

        return count;
    }

    private static void Signal(string staging, string name, string text = "") => File.WriteAllText(Path.Combine(staging, name), text);

    private static void Started(string staging, string slug)
    {
        Directory.CreateDirectory(Path.Combine(staging, SandboxStaging.Stories));
        File.WriteAllText(Path.Combine(staging, SandboxStaging.Stories, slug + ".started"), string.Empty);
    }

    private static void Ended(string staging, string slug, int code, bool skipped = false)
    {
        Directory.CreateDirectory(Path.Combine(staging, SandboxStaging.Stories));
        File.WriteAllText(
            Path.Combine(staging, SandboxStaging.Stories, slug + ".json"),
            new JsonObject { ["slug"] = slug, ["exitCode"] = code, ["message"] = code == 0 ? "recorded" : "failed", ["skipped"] = skipped }.ToJsonString());
    }

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;

    private string Staging() => Directory.CreateDirectory(Path.Combine(root, "staging-" + Guid.NewGuid().ToString("N"))).FullName;

    private string Evidence(string slug) => TestRunner.EvidenceFor(Paths().WorkFor(slug), null, RunKind.Record);

    private ProjectPaths Paths() => ProjectPaths.Defaults(Path.Combine(root, "project"));

    private SandboxStory Story(string slug, params RunKind[] kinds)
        => new(slug, [.. (kinds.Length == 0 ? [RunKind.Record] : kinds).Select(kind =>
            new SandboxPlay(kind, null, TestRunner.EvidenceFor(Paths().WorkFor(slug), null, kind), [new TestCommand(["Stories.dll", "-class", $"Shop.{slug}"], SandboxFolders.Tests, true)]))]);

    private static SandboxTimeouts Timeouts()
        => new(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10));

    private static WsbConfiguration Configuration() => new([], null, true, true, 4096);

    private SandboxRequest Request(
        IReadOnlyList<SandboxStory> stories,
        IReadOnlyList<SandboxInstaller>? installers = null,
        string? between = null,
        bool stopOnError = false,
        (int, int)? screen = null,
        SandboxTools? tools = null)
    {
        var project = Path.Combine(root, "project");

        return new SandboxRequest(
            Paths(),
            null,
            Path.Combine(project, "bin", "Debug", "net10.0", "Stories.dll"),
            stories[0].Slug,
            [],
            tools ?? new SandboxTools(null, null, null),
            installers ?? [],
            new SandboxEntry(),
            screen,
            ViaLogon: false,
            Stories: stories,
            BetweenStories: between,
            StopOnError: stopOnError);
    }

    private sealed class FakeLauncher : ISandboxLauncher
    {
        public int Launches { get; private set; }

        public bool Stopped { get; private set; }

        public string Name => "fake";

        public bool CanStop => true;

        public Task<bool> AnyRunningAsync() => Task.FromResult(false);

        public Task LaunchAsync(WsbConfiguration configuration, string wsbPath)
        {
            Launches++;

            return Task.CompletedTask;
        }

        public Task KickAsync() => Task.CompletedTask;

        public Task StopAsync()
        {
            Stopped = true;

            return Task.CompletedTask;
        }
    }
}

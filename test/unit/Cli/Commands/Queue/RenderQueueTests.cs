using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// <c>cueline render &lt;assembly&gt; &lt;slug&gt; &lt;slug&gt;…</c> and <c>--all</c>: many films, one after
/// another, each with its own result — without rendering anything: each film is a delegate that
/// succeeds, fails, writes the STOP file or runs out of time as the test tells it.
/// </summary>
public sealed class RenderQueueTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public RenderQueueTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        // A run ended by --timeout is ended with its whole tree, but on Windows a killed child (the
        // ping of the timeout test) lets go of its working folder a moment after it is gone; the CI
        // runner deletes faster than that. Try for a few seconds, then leave the temporary folder.
        for (var attempt = 0; Directory.Exists(root); attempt++)
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException) when (attempt < 50)
            {
                Thread.Sleep(100);
            }
            catch (IOException)
            {
                break;
            }
        }

        GC.SuppressFinalize(this);
    }

    [CuelineStory(Slug = "remembered", Order = 1)]
    private sealed class Remembered
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.")];
    }

    /// <summary>
    /// Why: one command line has to say whether it is one film or a queue, and which stories: the
    /// assembly is the first argument only when it names one, an option's value is never a story, and
    /// a queue is asked for by --all, more than one story, or an option only a queue has. A single
    /// story with none of those stays the render it always was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_command_line_says_which_stories_and_whether_it_is_a_queue()
    {
        var withAssembly = RenderQueue.Split(["bin/Stories.dll", "a", "--lang", "pl", "b", "--isolated"]);
        var contract = RenderQueue.Split(["a", "--timeout", "90", "b"]);
        var story = RenderQueue.Split(["--story", "a", "--formats", "vertical"]);

        Assert.Equal("bin/Stories.dll", withAssembly.Assembly);
        Assert.Equal(["a", "b"], withAssembly.Slugs);
        Assert.Null(contract.Assembly);
        Assert.Equal(["a", "b"], contract.Slugs);
        Assert.Null(story.Assembly);
        Assert.Equal(["a"], story.Slugs);

        Assert.True(RenderQueue.Asked(["bin/Stories.dll", "a", "b"]));
        Assert.True(RenderQueue.Asked(["bin/Stories.dll", "--all"]));
        Assert.True(RenderQueue.Asked(["--all"]));
        Assert.True(RenderQueue.Asked(["bin/Stories.dll", "a", "--timeout", "90"]));
        Assert.True(RenderQueue.Asked(["a", "--stop-on-error"]));
        Assert.False(RenderQueue.Asked(["bin/Stories.dll", "a", "--lang", "pl", "--isolated"]));
        Assert.False(RenderQueue.Asked(["a", "--variant", "short"]));

        Assert.Equal(TimeSpan.FromMinutes(90), RenderQueue.Timeout("90"));
        Assert.Equal(TimeSpan.FromMinutes(1.5), RenderQueue.Timeout("1.5"));
        Assert.Null(RenderQueue.Timeout(null));
        Assert.Throws<CuelineException>(() => RenderQueue.Timeout("0"));
        Assert.Throws<CuelineException>(() => RenderQueue.Timeout("soon"));
    }

    /// <summary>
    /// Why: --all has to make the films in an order a person can predict and follow: by line (the
    /// stories in no line first, a story naming none falling into the default line), then by place in
    /// the line (Order, the films' numbers; those with none after), then by slug.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void All_orders_by_line_then_order_then_slug()
    {
        var lines = new Dictionary<string, JsonObject>(StringComparer.Ordinal)
        {
            ["admin"] = new(),
            ["customer"] = new() { ["default"] = true },
        };
        var stories = new[]
        {
            new StoryEntry("zeta", 0),
            new StoryEntry("orders", 2, Line: "admin"),
            new StoryEntry("users", 1, Line: "admin"),
            new StoryEntry("checkout", 2),
            new StoryEntry("basket", 1),
            new StoryEntry("alpha", 0),
            new StoryEntry("audit", 0, Line: "admin"),
        };

        Assert.Equal(
            ["users", "orders", "audit", "basket", "checkout", "alpha", "zeta"],
            RenderQueue.Order(stories, lines));

        // Without lines, everything is in none.
        Assert.Equal(["basket", "checkout", "alpha", "zeta"], RenderQueue.Order(stories.Where(s => s.Line is null), new Dictionary<string, JsonObject>()));
    }

    /// <summary>
    /// Why: in a queue of 88 films, one that fails must not cost the other 87. Each film gets its own
    /// result, with how long it took and why it failed in one line, and the queue goes on.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_film_that_fails_does_not_stop_the_queue()
    {
        var made = new List<string>();
        using var output = new StringWriter();

        var films = await RenderQueue.EachAsync(
            ["a", "b", "c"],
            (slug, _) =>
            {
                made.Add(slug);

                return slug == "b"
                    ? throw new Cueline.Render.RenderException("The story did not play: 'dotnet test' finished with exit code 1.\nNothing was cut.")
                    : Task.CompletedTask;
            },
            Control(),
            output);

        Assert.Equal(["a", "b", "c"], made);
        Assert.Equal([QueueOutcome.Ok, QueueOutcome.Failed, QueueOutcome.Ok], films.Select(f => f.Outcome));
        Assert.Equal("The story did not play: 'dotnet test' finished with exit code 1.: Nothing was cut.", films[1].Reason);
        Assert.DoesNotContain('\n', films[1].Reason!);
    }

    /// <summary>
    /// Why: --stop-on-error is the one way a failure ends a queue: no further film starts, and each
    /// one left is listed as skipped with why, not silently missing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Stop_on_error_skips_every_film_after_a_failure()
    {
        var made = new List<string>();

        var films = await RenderQueue.EachAsync(
            ["a", "b", "c", "d"],
            (slug, _) =>
            {
                made.Add(slug);

                return slug == "b" ? throw new CuelineException("broken") : Task.CompletedTask;
            },
            Control(stopOnError: true),
            TextWriter.Null);

        Assert.Equal(["a", "b"], made);
        Assert.Equal([QueueOutcome.Ok, QueueOutcome.Failed, QueueOutcome.Skipped, QueueOutcome.Skipped], films.Select(f => f.Outcome));
        Assert.All(films.Skip(2), f => Assert.Contains("--stop-on-error", f.Reason, StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: the STOP file is how a person ends a long queue without killing it: the film being made
    /// finishes, no further one starts, the rest are skipped with why — and the file is removed, so it
    /// stops this queue and not the next. One left from before the queue started is removed at once,
    /// or it would stop the queue after its first film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_stop_file_ends_the_queue_after_the_film_being_made_and_is_removed()
    {
        var control = Control();
        using var output = new StringWriter();

        File.WriteAllText(control.StopFile, string.Empty);
        control.ClearStale(output);

        Assert.False(File.Exists(control.StopFile));
        Assert.Contains("from before this queue was removed", output.ToString(), StringComparison.Ordinal);

        var made = new List<string>();
        var films = await RenderQueue.EachAsync(
            ["a", "b", "c"],
            (slug, _) =>
            {
                made.Add(slug);

                // Created while "a" is being made: "a" still finishes.
                if (slug == "a")
                    File.WriteAllText(control.StopFile, string.Empty);

                return Task.CompletedTask;
            },
            control,
            output);

        Assert.Equal(["a"], made);
        Assert.Equal([QueueOutcome.Ok, QueueOutcome.Skipped, QueueOutcome.Skipped], films.Select(f => f.Outcome));
        Assert.All(films.Skip(1), f => Assert.Contains("STOP", f.Reason, StringComparison.Ordinal));
        Assert.False(File.Exists(control.StopFile));
        Assert.Contains("STOP — stopped after the film being made", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: --timeout limits each film on its own. A film whose time is up is ended — its token is
    /// cancelled, which ends its test run with everything it started — and failed with that said; the
    /// next film still gets its full time.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_film_that_runs_out_of_time_fails_and_the_next_one_plays()
    {
        var films = await RenderQueue.EachAsync(
            ["slow", "quick"],
            (slug, cancel) => slug == "slow" ? Task.Delay(Timeout.Infinite, cancel) : Task.CompletedTask,
            Control(timeout: TimeSpan.FromMilliseconds(100)),
            TextWriter.Null);

        Assert.Equal(QueueOutcome.Failed, films[0].Outcome);
        Assert.Contains("did not finish within", films[0].Reason, StringComparison.Ordinal);
        Assert.Contains("--timeout", films[0].Reason, StringComparison.Ordinal);
        Assert.Equal(QueueOutcome.Ok, films[1].Outcome);
    }

    /// <summary>
    /// Why: --timeout has to end a film whatever it is doing, not only while it records. A story played
    /// through "test.command" is first described by a run of that command, and --frames-only plays only
    /// its stills: both runs are ended with everything they started when the film's time is up, or a
    /// hung command would hold the whole queue for ever.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_timeout_ends_a_describing_or_frames_only_run_too()
    {
        var project = Directory.CreateDirectory(Path.Combine(root, "contract")).FullName;
        var command = OperatingSystem.IsWindows() ? "ping -n 120 127.0.0.1 >nul" : "sleep 120";

        File.WriteAllText(
            Path.Combine(project, ProjectConfig.FileName),
            new JsonObject { ["test"] = new JsonObject { ["command"] = command } }.ToJsonString());

        var workspace = Cli.Workspace.ForProject(project);
        var took = System.Diagnostics.Stopwatch.StartNew();

        using (var limit = new CancellationTokenSource(TimeSpan.FromSeconds(1)))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Cli.Commands.Render.RunAsync(
                workspace, "s", null, silent: true, measure: false, framesOnly: true, [], isolated: false, null, null,
                new FakeMachine(HostOs.Windows), prechecked: true, limit.Token));
        }

        using (var limit = new CancellationTokenSource(TimeSpan.FromSeconds(1)))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Cli.Commands.Render.SayAsync(workspace, "s", silent: true, limit.Token));
        }

        Assert.True(took.Elapsed < TimeSpan.FromSeconds(60), $"The runs were not ended: {took.Elapsed}.");
    }

    /// <summary>
    /// Why: a film out of time is said to have been "ended with everything it started" — only true when
    /// it was. When ending the run fails (a process of its tree refuses, or the run is still there
    /// afterwards), the film fails saying so, so nobody starts the next film over a run still on the
    /// screen; and the wait for it is bounded, never for ever.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_run_that_cannot_be_ended_is_said_so_and_not_waited_on_for_ever()
    {
        using var ended = Long();
        using (var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(200)))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Cli.Commands.Render.WaitAsync(ended, limit.Token));

        Assert.True(ended.HasExited);

        using var refused = Long();

        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
            var failed = await Assert.ThrowsAsync<Cueline.Render.RenderException>(() => Cli.Commands.Render.WaitAsync(
                refused, _ => throw new AggregateException(new System.ComponentModel.Win32Exception(5, "Access is denied.")), TimeSpan.FromMilliseconds(300), limit.Token));

            Assert.Contains("could not be ended", failed.Message, StringComparison.Ordinal);
            Assert.Contains("Access is denied.", failed.Message, StringComparison.Ordinal);
        }
        finally
        {
            refused.Kill(entireProcessTree: true);
            await refused.WaitForExitAsync(TestContext.Current.CancellationToken);
        }

        static System.Diagnostics.Process Long()
        {
            var start = OperatingSystem.IsWindows()
                ? new System.Diagnostics.ProcessStartInfo("cmd.exe", "/d /c ping -n 120 127.0.0.1 >nul")
                : new System.Diagnostics.ProcessStartInfo("/bin/sh", "-c \"sleep 120\"");

            start.UseShellExecute = false;
            start.CreateNoWindow = true;

            return System.Diagnostics.Process.Start(start)!;
        }
    }

    /// <summary>
    /// Why: the end of a queue is read by a person and by a script. Every film is listed with ok,
    /// FAILED or skipped, how long it took and why; queue.json in the cache carries the same, and each
    /// film made or failed keeps its last render beside its working files — never one skipped, and
    /// never in a story folder that does not exist yet.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_summary_lists_every_film_and_is_written_for_scripts()
    {
        var workspace = Workspace();
        var films = new[]
        {
            new QueuedFilm("a", QueueOutcome.Ok, TimeSpan.FromSeconds(192), null),
            new QueuedFilm("b", QueueOutcome.Failed, TimeSpan.FromSeconds(62), "The story did not play."),
            new QueuedFilm("c", QueueOutcome.Skipped, TimeSpan.Zero, Isolated.QueueStopped),
        };

        Directory.CreateDirectory(workspace.ArtifactsFor("a"));
        Directory.CreateDirectory(workspace.ArtifactsFor("c"));

        using var output = new StringWriter();
        RenderQueue.Summary(films, output);
        RenderQueue.Write(workspace, films, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddMinutes(5), output);

        var said = output.ToString();
        Assert.Contains("3 film(s): 1 ok, 1 failed, 1 skipped", said, StringComparison.Ordinal);
        Assert.Contains("ok       a     3m 12s", said, StringComparison.Ordinal);
        Assert.Contains("FAILED   b     1m 02s  The story did not play.", said, StringComparison.Ordinal);
        Assert.Contains("skipped  c          —  " + Isolated.QueueStopped, said, StringComparison.Ordinal);

        var queue = JsonNode.Parse(File.ReadAllText(Path.Combine(workspace.Paths.Cache, RenderQueue.SummaryFileName)))!;
        Assert.Equal("1970-01-01T00:00:00Z", queue["startedAt"]!.GetValue<string>());
        Assert.Equal(1, queue["failed"]!.GetValue<int>());
        Assert.Equal(["ok", "failed", "skipped"], queue["films"]!.AsArray().Select(f => f!["outcome"]!.GetValue<string>()));
        Assert.Equal(192, queue["films"]![0]!["seconds"]!.GetValue<double>());

        var last = RenderQueue.LastRender(workspace.ArtifactsFor("a"))!;
        Assert.True(last["ok"]!.GetValue<bool>());
        Assert.Equal("1970-01-01T00:05:00Z", last["at"]!.GetValue<string>());
        Assert.Null(RenderQueue.LastRender(workspace.ArtifactsFor("c")));
        Assert.False(Directory.Exists(workspace.ArtifactsFor("b")));
    }

    /// <summary>
    /// Why: a project's scripts ask describe whether a film needs rendering again; "lastRender" says
    /// when it was last rendered, whether that worked and why not — null for a story never rendered
    /// since this was kept.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Describe_says_how_each_storys_last_render_went()
    {
        var workspace = Workspace();
        var read = StoryReader.Read(typeof(Remembered));
        JsonNode Last() => Describe.Build(
            workspace,
            [new DescribedStory(StepsFile.ToDocument(read), nameof(Remembered), typeof(Remembered).FullName)],
            [new StoryPlace(read.Slug, read.Order, read.Line)],
            null,
            null)["stories"]![0]!;

        Assert.Null(Last()["lastRender"]);

        Directory.CreateDirectory(workspace.ArtifactsFor("remembered"));
        RenderQueue.Remember(
            workspace.ArtifactsFor("remembered"), new QueuedFilm("remembered", QueueOutcome.Failed, TimeSpan.FromSeconds(3), "broken"), DateTimeOffset.UnixEpoch);

        var last = Last()["lastRender"]!;
        Assert.False(last["ok"]!.GetValue<bool>());
        Assert.Equal("broken", last["reason"]!.GetValue<string>());
        Assert.Equal("1970-01-01T00:00:00Z", last["at"]!.GetValue<string>());
    }

    private QueueControl Control(bool stopOnError = false, TimeSpan? timeout = null)
    {
        var cache = Directory.CreateDirectory(Path.Combine(root, ".cueline", "cache")).FullName;

        return new QueueControl(Path.Combine(cache, RenderQueue.StopFileName), stopOnError, timeout);
    }

    private Workspace Workspace()
    {
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), "{ \"languages\": [\"en\"] }");

        var config = ProjectConfig.Load(root);

        return new Workspace(root, config, ProjectPaths.For(root, config), null, null);
    }
}

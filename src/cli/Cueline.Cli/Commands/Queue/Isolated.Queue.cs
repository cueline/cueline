using Cueline.Artifacts;
using Cueline.Cli.Sandbox;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class Isolated
{
    /// <summary>
    /// Records a queue of stories in one Windows Sandbox: started once — tools, fonts, environment,
    /// installers and the tests copied in once — then every story measured (when due) and recorded in
    /// turn, each one's result read as it is written. A story that takes longer than
    /// <paramref name="perFilm"/> closes that Sandbox; the stories it did not reach get a new one. A
    /// Sandbox that cannot start, or whose setup fails, fails every story left with what it said.
    /// </summary>
    /// <param name="workspace">The project.</param>
    /// <param name="stories">The stories, in the order they play.</param>
    /// <param name="language">One language instead of every one.</param>
    /// <param name="measure">Time the actions first, where they are not timed yet.</param>
    /// <param name="machine">This machine.</param>
    /// <param name="output">Where the progress goes.</param>
    /// <param name="perFilm">How long one story may take in the Sandbox: <c>--timeout</c>, or <c>"sandbox.timeoutMinutes"</c>.</param>
    /// <param name="stopOnError">Once a story fails, play none of the rest.</param>
    /// <param name="stopAsked">Whether the queue's STOP file is there.</param>
    /// <returns>Each story's recording, in order.</returns>
    public static async Task<IReadOnlyList<QueuedRecording>> RecordQueueAsync(
        Workspace workspace,
        IReadOnlyList<FoundStory> stories,
        Language? language,
        bool measure,
        IMachine machine,
        TextWriter output,
        TimeSpan perFilm,
        bool stopOnError,
        Func<bool> stopAsked)
    {
        ArgumentNullException.ThrowIfNull(stories);
        ArgumentNullException.ThrowIfNull(stopAsked);

        EnsurePossible(workspace, machine);

        var launcher = Launcher(machine);
        var found = stories.ToDictionary(s => s.Story.Slug, StringComparer.Ordinal);

        // A queue is set up from the project's own "sandbox" settings: one Sandbox, one set of them.
        foreach (var story in stories.Where(s => DiffersInSandbox(workspace, s.Story)))
            output.WriteLine(
                $"sandbox    WARNING — {story.Story.Slug} has \"sandbox\" settings of its own (its line or [CuelineSetting]); " +
                "a queue records every film in one Sandbox set up from the project's");

        if (Localhost(workspace.Config.Url))
            output.WriteLine(
                $"sandbox    WARNING — \"url\" is {workspace.Config.Url}: inside the Sandbox, localhost is the Sandbox itself. " +
                "Start the application there (\"sandbox.installers\") or use an address the Sandbox can reach");

        ConsoleCancelEventHandler stop = (_, _) => launcher.StopAsync().Wait(WsbLauncher.CommandTimeout);
        Console.CancelKeyPress += stop;

        try
        {
            return await InTurnAsync([.. stories.Select(s => s.Story.Slug)], OneSandboxAsync, stopAsked, output);
        }
        finally
        {
            Console.CancelKeyPress -= stop;
        }

        async Task<(IReadOnlyList<QueuedRecording> Done, IReadOnlySet<string> Again)> OneSandboxAsync(IReadOnlyList<string> slugs, int attempt)
        {
            var left = slugs.Select(slug => found[slug]).ToList();

            // The Sandbox before this one was closed a moment ago, and Windows runs one at a time.
            if (attempt > 0)
                await SandboxSession.WaitUntilClosedAsync(launcher, SandboxSession.ClosingTime);

            await SandboxSession.RefuseIfOpenAsync(launcher);

            var queue = left.Select(s => new SandboxStory(s.Story.Slug, Plays(workspace, s, language, measure))).ToList();
            var warnings = new List<string>();
            var request = QueueRequest(workspace, left, queue, machine, launcher is ClassicLauncher, stopOnError, warnings);

            foreach (var warning in warnings.Distinct(StringComparer.Ordinal))
                output.WriteLine($"sandbox    WARNING — {warning}");

            foreach (var play in queue.SelectMany(s => s.Plays))
                TestRunner.ClearEvidence(play.Evidence);

            foreach (var slug in request.Slugs)
                Directory.CreateDirectory(workspace.ArtifactsFor(slug));

            var (configuration, staging, wsb, session) = Stage(workspace, request, launcher, output);
            var run = await session.RunQueueAsync(configuration, wsb, staging, request.Slugs, perFilm, stopAsked);

            return Settle(queue, left.ToDictionary(s => s.Story.Slug, s => s.Type.FullName!, StringComparer.Ordinal), run, stopOnError, launcher.CanStop, perFilm, staging);
        }
    }

    /// <summary>
    /// The stories of a queue through as many Sandboxes as it takes: <paramref name="sandbox"/> plays
    /// those left in one and says what each came to and which go into the next one. A STOP before a
    /// Sandbox skips every story left. A Sandbox that cannot be prepared, started or read — a
    /// <see cref="RenderException"/>, or the disk refusing — fails only the stories it was given:
    /// those already settled by an earlier Sandbox keep their outcome, so what they recorded is still cut.
    /// </summary>
    /// <param name="slugs">The stories, in order.</param>
    /// <param name="sandbox">Plays the stories left in one Sandbox; its second argument counts the Sandboxes before it.</param>
    /// <param name="stopAsked">Whether the queue's STOP file is there.</param>
    /// <param name="output">Where the progress goes.</param>
    /// <returns>Each story's recording, in order.</returns>
    internal static async Task<IReadOnlyList<QueuedRecording>> InTurnAsync(
        IReadOnlyList<string> slugs,
        Func<IReadOnlyList<string>, int, Task<(IReadOnlyList<QueuedRecording> Done, IReadOnlySet<string> Again)>> sandbox,
        Func<bool> stopAsked,
        TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(slugs);
        ArgumentNullException.ThrowIfNull(sandbox);
        ArgumentNullException.ThrowIfNull(stopAsked);
        ArgumentNullException.ThrowIfNull(output);

        var settled = new Dictionary<string, QueuedRecording>(StringComparer.Ordinal);
        IReadOnlyList<string> left = slugs;

        for (var attempt = 0; left.Count > 0; attempt++)
        {
            if (stopAsked())
            {
                foreach (var slug in left)
                    settled[slug] = QueuedRecording.Skip(slug, QueueStopped);

                break;
            }

            try
            {
                var (done, again) = await sandbox(left, attempt);

                foreach (var each in done)
                    settled[each.Slug] = each;

                var next = left.Where(again.Contains).ToList();

                // Every new Sandbox has to get further than the one before it, or the queue never ends.
                if (next.Count >= left.Count)
                {
                    foreach (var slug in next)
                        settled[slug] = QueuedRecording.Fail(slug, "not played: the Sandbox closed before it reached any story");

                    break;
                }

                left = next;

                if (left.Count > 0)
                    output.WriteLine($"sandbox    a new Windows Sandbox for the {left.Count} film(s) left");
            }
            catch (Exception ex) when (ex is RenderException or IOException or UnauthorizedAccessException)
            {
                foreach (var slug in left.Where(s => !settled.ContainsKey(s)))
                    settled[slug] = QueuedRecording.Fail(slug, ex.Message);

                break;
            }
        }

        return [.. slugs.Select(s => settled.TryGetValue(s, out var each) ? each : QueuedRecording.Fail(s, "not recorded"))];
    }

    /// <summary>Why a film was not played after the queue's STOP file appeared.</summary>
    internal const string QueueStopped = "not played: the STOP file asked the queue to stop";

    /// <summary>Why a film was not played after an earlier one failed with <c>--stop-on-error</c>.</summary>
    internal const string QueueHalted = "not played: an earlier film failed (--stop-on-error)";

    /// <summary>
    /// What one Sandbox's run of a queue comes to, story by story: recorded (its every play went
    /// through and left its file), failed, or skipped — and which stories are to go into a new
    /// Sandbox because this one was closed before reaching them.
    /// </summary>
    /// <param name="queue">The stories that went into this Sandbox, in order.</param>
    /// <param name="types">Each story's class, for the message when no test of it ran.</param>
    /// <param name="run">What the Sandbox said.</param>
    /// <param name="stopOnError">Once a story fails, play none of the rest.</param>
    /// <param name="canRestart">Whether a closed Sandbox can be followed by another: only with wsb, which can close one.</param>
    /// <param name="perFilm">How long one story could take, for the message.</param>
    /// <param name="staging">The staging folder, for the message.</param>
    internal static (IReadOnlyList<QueuedRecording> Done, IReadOnlySet<string> Again) Settle(
        IReadOnlyList<SandboxStory> queue,
        IReadOnlyDictionary<string, string> types,
        SandboxQueueRun run,
        bool stopOnError,
        bool canRestart,
        TimeSpan perFilm,
        string staging)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(run);

        var done = new List<QueuedRecording>();
        var again = new HashSet<string>(StringComparer.Ordinal);
        var log = Path.Combine(staging, SandboxStaging.Log);
        var failed = false;

        foreach (var story in queue)
        {
            if (Outcome(story, run, types, failed && stopOnError, canRestart, perFilm, log) is not { } each)
            {
                again.Add(story.Slug);

                continue;
            }

            failed |= !each.Ok && !each.Skipped;
            done.Add(each with { Duration = run.Durations.TryGetValue(story.Slug, out var took) ? took : null });
        }

        return (done, again);
    }

    /// <summary>
    /// What one story of a Sandbox's run comes to, in the order that decides it: what the story said,
    /// its time running out, an earlier failure with <c>--stop-on-error</c>, a STOP — or <c>null</c>
    /// when it goes into a new Sandbox.
    /// </summary>
    private static QueuedRecording? Outcome(
        SandboxStory story, SandboxQueueRun run, IReadOnlyDictionary<string, string> types, bool halted, bool canRestart, TimeSpan perFilm, string log)
    {
        var slug = story.Slug;

        if (run.Stories.TryGetValue(slug, out var said))
            return Said(story, said, types.GetValueOrDefault(slug), log);

        if (slug == run.TimedOut)
            return QueuedRecording.Fail(
                slug,
                $"did not finish within {perFilm.TotalMinutes:0.#} minute(s) in Windows Sandbox (--timeout, or \"sandbox.timeoutMinutes\"); " +
                $"the Sandbox was closed. What it printed is in {log}.");

        if (halted)
            return QueuedRecording.Skip(slug, QueueHalted);

        if (run.StopSent)
            return QueuedRecording.Skip(slug, QueueStopped);

        if (run.TimedOut is not null && canRestart)
            return null;

        return QueuedRecording.Fail(slug, NotReached(run, log));
    }

    /// <summary>A story the Sandbox said something about: skipped, failed, or recorded once its every play left its file.</summary>
    private static QueuedRecording Said(SandboxStory story, SandboxStoryResult said, string? type, string log)
    {
        if (said.Skipped)
            return QueuedRecording.Skip(story.Slug, said.Message ?? "not played");

        if (said.ExitCode != 0)
        {
            var why = said.ExitCode == TestRunner.ZeroTestsRan && type is not null ? $" No test of '{type}' was found to run." : string.Empty;

            return QueuedRecording.Fail(
                story.Slug,
                $"The story did not play in Windows Sandbox: {said.Message ?? $"exit code {said.ExitCode}."}{why} What it printed is in {log}.");
        }

        try
        {
            foreach (var play in story.Plays)
                TestRunner.RequireEvidence(play.Evidence, type ?? story.Slug);

            return QueuedRecording.Recorded(story.Slug);
        }
        catch (RenderException ex)
        {
            return QueuedRecording.Fail(story.Slug, ex.Message);
        }
    }

    /// <summary>Why a story the Sandbox never reached was not played, when no new Sandbox can follow.</summary>
    private static string NotReached(SandboxQueueRun run, string log)
    {
        if (run.TimedOut is not null)
            return $"not played: the Sandbox was stopped after {run.TimedOut} took too long, and without the wsb command line Cueline cannot close it to start another";

        return run.Result is { ExitCode: not 0, Message: { } message }
            ? $"not played: the Sandbox failed before it — {message} What it printed is in {log}."
            : $"not played: the Sandbox ended before it. What it printed is in {log}.";
    }

    private static SandboxRequest QueueRequest(
        Workspace workspace, List<FoundStory> stories, List<SandboxStory> queue, IMachine machine, bool viaLogon, bool stopOnError, ICollection<string> warnings)
    {
        var first = Request(workspace, stories[0].Story, [], machine, viaLogon, warnings);

        // The desktop has to hold the largest picture of them all.
        var screens = stories
            .Select(s => Screen(workspace.ConfigFor(new ConfigScope(s.Story.Line, s.Story.Settings.Count > 0 ? s.Story.Settings : null))))
            .ToList();

        return first with
        {
            Slug = queue[0].Slug,
            Plays = [],
            Settings = workspace.Config.Sandbox,
            Screen = first.Screen is null ? null : (screens.Max(s => s.Width), screens.Max(s => s.Height)),
            Stories = queue,
            BetweenStories = BetweenStories(workspace),
            StopOnError = stopOnError,
        };
    }

    /// <summary>
    /// <c>"sandbox.betweenStories"</c>: the <c>.ps1</c> run inside between two films of a queue — to
    /// close what a story's own teardown leaves open — found on this machine, or <c>null</c> when none is named.
    /// </summary>
    /// <exception cref="RenderException">It is not a file, or not a .ps1.</exception>
    internal static string? BetweenStories(Workspace workspace)
    {
        var named = workspace.Config.Sandbox.BetweenStories;

        if (string.IsNullOrWhiteSpace(named))
            return null;

        var path = workspace.Paths.Resolve(named);

        if (!File.Exists(path))
            throw new RenderException($"\"sandbox.betweenStories\" names '{named}', which is not a file: {path}.");

        if (!Path.GetExtension(path).Equals(".ps1", StringComparison.OrdinalIgnoreCase))
            throw new RenderException($"\"sandbox.betweenStories\" names '{named}'. It is run with PowerShell, so it has to be a .ps1.");

        return path;
    }
}

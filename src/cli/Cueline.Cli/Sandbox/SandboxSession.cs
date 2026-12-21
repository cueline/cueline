using Cueline.Render;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// One run in the Sandbox, from launch to result: refuses when one is open already, launches it,
/// keeps asking the bootstrap to start until it has, passes every line of its log on as it comes,
/// and waits for <c>result.json</c> — within the timeouts — then closes the Sandbox.
/// <para>
/// Time and waiting are handed in, so the protocol is tested in milliseconds without a Sandbox.
/// </para>
/// </summary>
internal sealed class SandboxSession(
    ISandboxLauncher launcher,
    SandboxTimeouts timeouts,
    TextWriter output,
    Func<DateTimeOffset>? now = null,
    Func<TimeSpan, Task>? delay = null)
{
    private readonly Func<DateTimeOffset> _now = now ?? (() => DateTimeOffset.UtcNow);
    private readonly Func<TimeSpan, Task> _delay = delay ?? (t => Task.Delay(t));

    /// <summary>The prefix every line from inside the Sandbox is printed with.</summary>
    public const string Prefix = "sandbox    ";

    /// <summary>Runs it, and hands back what the bootstrap said.</summary>
    /// <exception cref="RenderException">A Sandbox was open already, it did not start, or it did not finish in time.</exception>
    public async Task<SandboxResult> RunAsync(WsbConfiguration configuration, string wsbPath, string staging)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        await RefuseIfOpenAsync(launcher);

        var log = new LogTail(Path.Combine(staging, SandboxStaging.Log));
        var began = _now();
        SandboxResult? result = null;

        output.WriteLine($"sandbox    starting Windows Sandbox ({launcher.Name}) — {wsbPath}");

        try
        {
            // Inside the try: a launch that fails half-way — started, but its window would not open —
            // still leaves a Sandbox to close.
            await launcher.LaunchAsync(configuration, wsbPath);
            await WaitForStartAsync(wsbPath, staging, began);

            while ((result = SandboxStaging.TryReadResult(staging)) is null)
            {
                Print(log);

                if (_now() - began > timeouts.Total)
                    throw new RenderException(
                        $"The recording in Windows Sandbox did not finish within {Minutes(timeouts.Total)} " +
                        "(\"sandbox.timeoutMinutes\" in cueline.json). " +
                        $"What it printed is in {Path.Combine(staging, SandboxStaging.Log)}.");

                await _delay(timeouts.Poll);
            }

            Print(log);

            return result;
        }
        finally
        {
            await CloseAsync(finished: result is not null);
        }
    }

    /// <summary>
    /// Runs a queue in one Sandbox: launched and set up once, then every story in turn, each one's
    /// result read as soon as it is written. Hands back what each story said — and, when one of them
    /// takes longer than <paramref name="perFilm"/>, which one: the Sandbox is closed then, because
    /// nothing on this machine can end one play inside it, and the stories it did not reach have no
    /// result. A story is timed from when it is seen to start; the time between two stories (the
    /// <c>"sandbox.betweenStories"</c> script) counts towards the next. The setup — tools, fonts,
    /// installers, the tests copied in — has <c>"sandbox.timeoutMinutes"</c> (<see cref="SandboxTimeouts.Total"/>).
    /// </summary>
    /// <param name="configuration">The Sandbox's configuration.</param>
    /// <param name="wsbPath">Its file, for the person to open by hand.</param>
    /// <param name="staging">The staging folder.</param>
    /// <param name="slugs">The stories, in the order they play.</param>
    /// <param name="perFilm">How long one story may take.</param>
    /// <param name="stopAsked">Asked on every look: <c>true</c> once the queue's STOP file is there, and the Sandbox is then asked to play no further story.</param>
    /// <exception cref="RenderException">A Sandbox was open already, it did not start, or its setup did not finish in time.</exception>
    public async Task<SandboxQueueRun> RunQueueAsync(
        WsbConfiguration configuration, string wsbPath, string staging, IReadOnlyList<string> slugs, TimeSpan perFilm, Func<bool> stopAsked)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(slugs);
        ArgumentNullException.ThrowIfNull(stopAsked);

        await RefuseIfOpenAsync(launcher);

        var log = new LogTail(Path.Combine(staging, SandboxStaging.Log));
        var began = _now();
        var stopSent = false;
        var finished = false;

        output.WriteLine($"sandbox    starting Windows Sandbox ({launcher.Name}) for {slugs.Count} film(s) — {wsbPath}");

        try
        {
            await launcher.LaunchAsync(configuration, wsbPath);
            await WaitForStartAsync(wsbPath, staging, began);

            var watch = new SandboxQueueWatch(slugs, staging, _now);

            while (true)
            {
                Print(log);

                if (!stopSent && stopAsked())
                {
                    SandboxStaging.RequestStop(staging);
                    stopSent = true;
                    output.WriteLine("sandbox    STOP — the Sandbox plays no further film after the one it is playing");
                }

                watch.Look();

                if (SandboxStaging.TryReadResult(staging) is { } result)
                {
                    Print(log);
                    watch.ReadTheRest();
                    finished = true;

                    return new SandboxQueueRun(watch.Results, watch.Durations, null, result, stopSent);
                }

                // Every story has ended and the script never said so: what each one said is all there is.
                if (watch.AllEndedLongerThan(timeouts.Start))
                {
                    output.WriteLine("sandbox    every film has ended, but the Sandbox did not finish: it is closed");

                    return new SandboxQueueRun(watch.Results, watch.Durations, null, null, stopSent);
                }

                if (watch.Late(perFilm) is { } late)
                {
                    output.WriteLine($"sandbox    {late} did not finish within {Minutes(perFilm)}: the Sandbox is closed");
                    watch.Overran(late);

                    return new SandboxQueueRun(watch.Results, watch.Durations, late, null, stopSent);
                }

                if (!watch.AnyStarted && _now() - began > timeouts.Total)
                    throw new RenderException(
                        $"Windows Sandbox did not get ready to record within {Minutes(timeouts.Total)} " +
                        "(\"sandbox.timeoutMinutes\" in cueline.json): the tools, fonts and installers come first. " +
                        $"What it printed is in {Path.Combine(staging, SandboxStaging.Log)}.");

                await _delay(timeouts.Poll);
            }
        }
        finally
        {
            await CloseAsync(finished);
        }
    }

    /// <summary>How long a queue waits for the Sandbox it has just closed to be gone, before starting the next one.</summary>
    public static readonly TimeSpan ClosingTime = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Waits, up to <paramref name="within"/>, until no Sandbox is running — for the one a queue has just
    /// closed, which may still be shutting down when the next one is wanted. Gives up quietly: the
    /// refusal that follows (<see cref="RefuseIfOpenAsync"/>) says what is wrong.
    /// </summary>
    /// <param name="launcher">The launcher, which knows whether one is running.</param>
    /// <param name="within">How long to wait at most.</param>
    /// <param name="delay">The wait between two looks; <see cref="Task.Delay(TimeSpan)"/> when <c>null</c>.</param>
    public static async Task WaitUntilClosedAsync(ISandboxLauncher launcher, TimeSpan within, Func<TimeSpan, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(launcher);

        delay ??= t => Task.Delay(t);

        var step = TimeSpan.FromSeconds(2);

        for (var waited = TimeSpan.Zero; waited < within && await launcher.AnyRunningAsync(); waited += step)
            await delay(step);
    }

    /// <summary>
    /// Refuses when a Sandbox is open already: Windows runs one at a time. Asked before anything is
    /// prepared too, so a run that cannot start never empties the folder a live Sandbox is writing to.
    /// </summary>
    /// <exception cref="RenderException">One is open.</exception>
    public static async Task RefuseIfOpenAsync(ISandboxLauncher launcher)
    {
        ArgumentNullException.ThrowIfNull(launcher);

        if (await launcher.AnyRunningAsync())
            throw new RenderException(
                "A Windows Sandbox is open already, and Windows runs one at a time. Close it and run this again.");
    }

    /// <summary>
    /// Waits until the bootstrap inside the Sandbox has started, asking it again every
    /// <see cref="SandboxTimeouts.Kick"/>, for at most <see cref="SandboxTimeouts.Start"/> after <paramref name="began"/>.
    /// </summary>
    /// <exception cref="RenderException">It did not start in time.</exception>
    private async Task WaitForStartAsync(string wsbPath, string staging, DateTimeOffset began)
    {
        var kicked = DateTimeOffset.MinValue;

        while (!SandboxStaging.HasStarted(staging))
        {
            if (_now() - began > timeouts.Start)
                throw new RenderException(
                    $"Windows Sandbox did not start the recording within {Minutes(timeouts.Start)}. " +
                    $"Its configuration is {wsbPath}: open it to start the same Sandbox by hand and see what it shows.");

            if (_now() - kicked >= timeouts.Kick)
            {
                await launcher.KickAsync();
                kicked = _now();
            }

            await _delay(timeouts.Poll);
        }
    }

    /// <summary>Closes the Sandbox, or — when Cueline cannot and the run did not finish — asks the person to.</summary>
    private async Task CloseAsync(bool finished)
    {
        if (launcher.CanStop)
            await launcher.StopAsync();
        else if (!finished)
            output.WriteLine("sandbox    close the Windows Sandbox window: Cueline cannot close it without the wsb command line");
    }

    private void Print(LogTail log)
    {
        foreach (var line in log.Read())
            output.WriteLine(Prefix + line);
    }

    private static string Minutes(TimeSpan span)
        => span.TotalMinutes >= 1 ? $"{span.TotalMinutes:0.#} minute(s)" : $"{span.TotalSeconds:0} second(s)";
}

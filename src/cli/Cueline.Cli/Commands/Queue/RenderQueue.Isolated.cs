using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class RenderQueue
{
    /// <summary>
    /// A queue recorded in one Windows Sandbox: every film's narration first (a film whose narration
    /// fails is not recorded), then the Sandbox records them all, then each recorded film is cut here.
    /// </summary>
    private static async Task<IReadOnlyList<QueuedFilm>> IsolatedAsync(
        Workspace workspace, IReadOnlyList<string> slugs, QueueOptions options, IMachine machine, QueueControl control, TextWriter output)
    {
        var tally = new IsolatedQueueTally(slugs);

        // 1. The narration of each film, as a render says it before recording.
        foreach (var slug in slugs)
        {
            if (control.Halt([.. tally.Settled.Values], output) is { } halted)
            {
                tally.Halt(halted, stopped: halted == Isolated.QueueStopped);
                break;
            }

            await NarrateAsync(workspace, slug, options, tally, output);
        }

        // 2. The recordings, in one Sandbox.
        if (tally.ToRecord.Count > 0)
            await RecordAllAsync(workspace, options, machine, control, tally, output);

        // 3. The cut of every film recorded — here, once the Sandbox is done.
        foreach (var slug in slugs.Where(s => !tally.Settled.ContainsKey(s)))
        {
            output.WriteLine();
            output.WriteLine($"queue      cut  {slug}");

            var started = DateTimeOffset.UtcNow;

            try
            {
                await Cut.CutAsync(workspace, slug, options.Film.Language, options.Film.Flavours, options.Film.Formats, options.Film.Variant, options.Film.Strict);

                tally.Settled[slug] = new QueuedFilm(slug, QueueOutcome.Ok, tally.Spent[slug] + (DateTimeOffset.UtcNow - started), null);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                tally.Settled[slug] = new QueuedFilm(slug, QueueOutcome.Failed, tally.Spent[slug] + (DateTimeOffset.UtcNow - started), Reason(ex));
            }
        }

        return [.. slugs.Select(s => tally.Settled[s])];
    }

    /// <summary>
    /// One film's narration, said as a render says it before recording — or, for a variant of a film
    /// with a recording, nothing: it is only cut again. A film whose narration fails is settled.
    /// </summary>
    private static async Task NarrateAsync(Workspace workspace, string slug, QueueOptions options, IsolatedQueueTally tally, TextWriter output)
    {
        output.WriteLine();
        output.WriteLine($"queue      narration  {slug}");

        var started = DateTimeOffset.UtcNow;

        try
        {
            if (options.Film.Variant is not null && Cut.HasRecording(workspace, slug, options.Film.Language))
            {
                output.WriteLine($"recording  kept: variant \"{options.Film.Variant}\" is cut from the recording there is");
                tally.CutOnly.Add(slug);
            }
            else
            {
                await Render.SayAsync(workspace, slug, options.Film.Silent);
                tally.ToRecord.Add(slug);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            tally.Settled[slug] = new QueuedFilm(slug, QueueOutcome.Failed, DateTimeOffset.UtcNow - started, Reason(ex));
            output.WriteLine($"queue      {slug}  FAILED — {tally.Settled[slug].Reason}");
        }

        tally.Spent[slug] += DateTimeOffset.UtcNow - started;
    }

    /// <summary>Records every film said in one Windows Sandbox, and settles those not recorded.</summary>
    private static async Task RecordAllAsync(
        Workspace workspace, QueueOptions options, IMachine machine, QueueControl control, IsolatedQueueTally tally, TextWriter output)
    {
        output.WriteLine();
        output.WriteLine($"queue      recording {tally.ToRecord.Count} film(s) in one Windows Sandbox");

        var perFilm = options.Timeout ?? TimeSpan.FromMinutes(Math.Max(1, workspace.Config.Sandbox.TimeoutMinutes));
        IReadOnlyList<QueuedRecording> recordings;

        try
        {
            recordings = await Isolated.RecordQueueAsync(
                workspace, [.. tally.ToRecord.Select(workspace.Story)], options.Film.Language, options.Film.Measure, machine, output, perFilm,
                options.StopOnError,
                () => File.Exists(control.StopFile));
        }
        catch (Exception ex) when (ex is RenderException or CuelineException or ProjectConfigException or IOException or UnauthorizedAccessException)
        {
            // No Sandbox could be had at all: the films to record fail with why, and the films
            // only to be cut again (a variant) are still cut.
            recordings = [.. tally.ToRecord.Select(slug => QueuedRecording.Fail(slug, Reason(ex)))];
        }

        foreach (var recording in recordings)
            tally.Recorded(recording, recording.Ok ? null : OneLine(recording.Reason));

        if (recordings.Any(r => r.Skipped && r.Reason == Isolated.QueueStopped))
            control.Honoured(output);
    }
}

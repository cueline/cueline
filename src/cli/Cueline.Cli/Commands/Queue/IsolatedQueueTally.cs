namespace Cueline.Cli.Commands;

/// <summary>
/// Where a queue recorded in one Windows Sandbox stands: the time each film has taken so far, the
/// films settled, and those said and waiting to be recorded — or only to be cut again.
/// </summary>
/// <param name="slugs">The films, in order.</param>
internal sealed class IsolatedQueueTally(IReadOnlyList<string> slugs)
{
    /// <summary>The time each film has taken so far.</summary>
    public Dictionary<string, TimeSpan> Spent { get; } = slugs.ToDictionary(s => s, _ => TimeSpan.Zero, StringComparer.Ordinal);

    /// <summary>The films that have come out one way or the other.</summary>
    public Dictionary<string, QueuedFilm> Settled { get; } = new(StringComparer.Ordinal);

    /// <summary>The films said and waiting for the Sandbox.</summary>
    public List<string> ToRecord { get; } = [];

    /// <summary>The films with a recording already, only to be cut again (a variant).</summary>
    public List<string> CutOnly { get; } = [];

    /// <summary>
    /// Skips every film not yet said. A STOP before the Sandbox has started stops the films already
    /// said too: recording them would be most of the queue's time. Their narration is kept for the next run.
    /// </summary>
    public void Halt(string halted, bool stopped)
    {
        if (stopped)
        {
            foreach (var said in ToRecord.Concat(CutOnly))
                Settled[said] = new QueuedFilm(said, QueueOutcome.Skipped, Spent[said], $"{halted} (its narration is kept)");

            ToRecord.Clear();
            CutOnly.Clear();
        }

        foreach (var left in slugs.Where(s => !Settled.ContainsKey(s) && !ToRecord.Contains(s) && !CutOnly.Contains(s)))
            Settled[left] = new QueuedFilm(left, QueueOutcome.Skipped, TimeSpan.Zero, halted);
    }

    /// <summary>Counts a film's time in the Sandbox, and settles it when it was not recorded.</summary>
    public void Recorded(QueuedRecording recording, string? reason)
    {
        Spent[recording.Slug] += recording.Duration ?? TimeSpan.Zero;

        if (!recording.Ok)
            Settled[recording.Slug] = new QueuedFilm(
                recording.Slug, recording.Skipped ? QueueOutcome.Skipped : QueueOutcome.Failed, Spent[recording.Slug], reason);
    }
}

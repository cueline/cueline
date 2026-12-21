namespace Cueline.Cli.Commands;

/// <summary>
/// What may end a queue between films — its STOP file, and <c>--stop-on-error</c> after a failure —
/// and how long one film may take.
/// </summary>
/// <param name="StopFile">The STOP file: <c>.cueline/cache/STOP</c>.</param>
/// <param name="StopOnError">Once a film fails, start none of the rest.</param>
/// <param name="Timeout">How long one film may take, or <c>null</c>.</param>
internal sealed record QueueControl(string StopFile, bool StopOnError, TimeSpan? Timeout)
{
    /// <summary>
    /// Removes a STOP file left from before this queue, and says so: it was meant for another queue,
    /// and honoured now it would stop this one after its first film.
    /// </summary>
    public void ClearStale(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        if (!File.Exists(StopFile))
            return;

        File.Delete(StopFile);
        output.WriteLine($"queue      a STOP file from before this queue was removed: {StopFile}");
    }

    /// <summary>
    /// Why the films not yet started will not be — the STOP file is there (it is removed: honoured),
    /// or a film failed with <c>--stop-on-error</c> — or <c>null</c> when the queue goes on.
    /// </summary>
    public string? Halt(IReadOnlyList<QueuedFilm> done, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(done);

        if (File.Exists(StopFile))
        {
            Honoured(output);

            return Commands.Isolated.QueueStopped;
        }

        return StopOnError && done.Any(f => f.Outcome == QueueOutcome.Failed) ? Commands.Isolated.QueueHalted : null;
    }

    /// <summary>Removes the STOP file once it has stopped the queue, and says so.</summary>
    public void Honoured(TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        if (File.Exists(StopFile))
            File.Delete(StopFile);

        output.WriteLine($"queue      STOP — stopped after the film being made, as {StopFile} asked; the file is removed");
    }
}

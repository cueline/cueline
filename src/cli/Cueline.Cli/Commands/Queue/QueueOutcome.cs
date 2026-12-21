namespace Cueline.Cli.Commands;

/// <summary>How one film of a queue came out.</summary>
internal enum QueueOutcome
{
    /// <summary>Made.</summary>
    Ok,

    /// <summary>Started, and failed.</summary>
    Failed,

    /// <summary>Not started: a STOP file, or an earlier failure with <c>--stop-on-error</c>.</summary>
    Skipped,
}

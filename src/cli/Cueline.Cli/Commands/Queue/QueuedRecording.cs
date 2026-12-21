namespace Cueline.Cli.Commands;

/// <summary>How one story of a queue came out of the Sandbox.</summary>
/// <param name="Slug">The story.</param>
/// <param name="Ok">Whether it was recorded, and left every file a recording leaves.</param>
/// <param name="Skipped">Whether it was not played at all: a STOP, or an earlier failure with <c>--stop-on-error</c>.</param>
/// <param name="Reason">Why it failed or was skipped, in one sentence; <c>null</c> when it was recorded.</param>
/// <param name="Duration">How long it played in the Sandbox, when that was seen.</param>
internal sealed record QueuedRecording(string Slug, bool Ok, bool Skipped, string? Reason, TimeSpan? Duration = null)
{
    /// <summary>Recorded.</summary>
    public static QueuedRecording Recorded(string slug) => new(slug, true, false, null);

    /// <summary>Played, and failed.</summary>
    public static QueuedRecording Fail(string slug, string reason) => new(slug, false, false, reason);

    /// <summary>Not played.</summary>
    public static QueuedRecording Skip(string slug, string reason) => new(slug, false, true, reason);
}

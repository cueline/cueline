namespace Cueline.Cli.Sandbox;

/// <summary>What one Sandbox said about a queue.</summary>
/// <param name="Stories">How each story it reached ended, by slug.</param>
/// <param name="Durations">How long each story it was seen to play took, by slug.</param>
/// <param name="TimedOut">The story that took too long, after which the Sandbox was closed; <c>null</c> when none did.</param>
/// <param name="Result">The script's own <c>result.json</c>, or <c>null</c> when the Sandbox was closed before it was written.</param>
/// <param name="StopSent">Whether the Sandbox was asked to stop, because the queue's STOP file appeared.</param>
internal sealed record SandboxQueueRun(
    IReadOnlyDictionary<string, SandboxStoryResult> Stories,
    IReadOnlyDictionary<string, TimeSpan> Durations,
    string? TimedOut,
    SandboxResult? Result,
    bool StopSent);

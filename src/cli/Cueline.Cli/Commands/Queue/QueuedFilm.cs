namespace Cueline.Cli.Commands;

/// <summary>One film of a queue: how it came out, how long it took, and why, in one line.</summary>
/// <param name="Slug">The story.</param>
/// <param name="Outcome">Made, failed or skipped.</param>
/// <param name="Duration">How long it took; zero for one skipped.</param>
/// <param name="Reason">Why it failed or was skipped, in one line; <c>null</c> when it was made.</param>
internal sealed record QueuedFilm(string Slug, QueueOutcome Outcome, TimeSpan Duration, string? Reason);

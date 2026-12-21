namespace Cueline.Cli.Commands;

/// <summary>What a queue is asked to do: every film as <c>cueline render</c> is asked for one, and the queue's own options.</summary>
/// <param name="Film">What each film is asked for.</param>
/// <param name="StopOnError">Once a film fails, start none of the rest.</param>
/// <param name="Timeout">How long one film may take, or <c>null</c> for as long as it takes.</param>
/// <param name="RenewIndex">Write the index of films afterwards (<c>--renew-index</c>).</param>
internal sealed record QueueOptions(RenderOptions Film, bool StopOnError, TimeSpan? Timeout, bool RenewIndex = false);

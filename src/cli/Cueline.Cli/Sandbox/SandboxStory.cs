namespace Cueline.Cli.Sandbox;

/// <summary>One story of a queue recorded in one Sandbox: its slug, and what to play for it, in order.</summary>
/// <param name="Slug">The story, whose working folder its recording lands in.</param>
/// <param name="Plays">Its measuring run when one is due, then its recordings.</param>
internal sealed record SandboxStory(string Slug, IReadOnlyList<SandboxPlay> Plays);

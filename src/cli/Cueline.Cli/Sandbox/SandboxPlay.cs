namespace Cueline.Cli.Sandbox;

/// <summary>What a run inside the Sandbox is asked to play: the story once, for one purpose and maybe one language.</summary>
/// <param name="Kind">Measure, record or frames.</param>
/// <param name="Language">The language filmed, or <c>null</c> when one recording serves every language.</param>
/// <param name="Evidence">The file the play leaves behind, on this machine — required once the Sandbox is done.</param>
/// <param name="Commands">The ways of playing it, in the order to try them, already rewritten for the Sandbox.</param>
internal sealed record SandboxPlay(RunKind Kind, string? Language, string Evidence, IReadOnlyList<TestCommand> Commands);

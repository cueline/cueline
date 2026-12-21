namespace Cueline.Cli;

/// <summary>One way of playing a story: <c>dotnet</c>'s arguments, where to start it, and whether to hold its output back.</summary>
/// <param name="Arguments">What follows <c>dotnet</c>.</param>
/// <param name="WorkingDirectory">Where the process starts.</param>
/// <param name="Buffered">Whether its output is shown only after it has finished, and only if it was not a refusal.</param>
internal sealed record TestCommand(IReadOnlyList<string> Arguments, string WorkingDirectory, bool Buffered);

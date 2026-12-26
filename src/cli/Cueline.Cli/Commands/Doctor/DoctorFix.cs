namespace Cueline.Cli.Commands;

/// <summary>
/// What fixes one failed check: the command a person would type, and — when Cueline can do it
/// itself — how to run it, and the question to ask first when "Run '...' now?" would not read well.
/// </summary>
internal sealed record DoctorFix(string Command, Func<Task<int>>? Run, string? Asks = null)
{
    /// <summary>What the person is told before they are asked — what a download is, say.</summary>
    public Func<Task<string?>>? Notice { get; init; }
}

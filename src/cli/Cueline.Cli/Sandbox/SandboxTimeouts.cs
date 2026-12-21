namespace Cueline.Cli.Sandbox;

/// <summary>How long a Sandbox run may take, and how often it is looked at.</summary>
/// <param name="Start">From launching the Sandbox until the bootstrap says it has started.</param>
/// <param name="Total">From launching until the result is written.</param>
/// <param name="Poll">How often the staging folder is looked at.</param>
/// <param name="Kick">How often the launcher is asked again to start the bootstrap, until it has.</param>
internal sealed record SandboxTimeouts(TimeSpan Start, TimeSpan Total, TimeSpan Poll, TimeSpan Kick)
{
    /// <summary>Five minutes to start, <paramref name="minutes"/> in all.</summary>
    public static SandboxTimeouts For(int minutes) => new(
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(Math.Max(1, minutes)),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(10));
}

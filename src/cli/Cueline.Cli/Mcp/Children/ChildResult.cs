using Cueline.Render.Scan;

namespace Cueline.Cli.Mcp;

/// <summary>What a child process did.</summary>
/// <param name="ExitCode">Its exit code, or -1 when it was stopped.</param>
/// <param name="Output">
/// What it printed, both streams, in the order the lines arrived — the beginning and the end of a
/// very long log, with a line saying how much of the middle was left out.
/// </param>
/// <param name="Standard">What it printed on standard output alone — where a command writes JSON. Never shortened.</param>
/// <param name="TimedOut">Whether it was stopped for running too long.</param>
/// <param name="Elapsed">How long it ran.</param>
internal sealed record ChildResult(int ExitCode, string Output, string Standard, bool TimedOut, TimeSpan Elapsed)
{
    /// <summary>Whether it finished, with exit code 0.</summary>
    public bool Succeeded => ExitCode == 0 && !TimedOut;

    /// <summary>The last lines of the output — the part that says how it ended.</summary>
    public string Tail(int lines)
    {
        // Hidden before it is cut: the last lines may start in the middle of a private key.
        var all = SecretDetectors.Hide(Output.TrimEnd('\n')).Split('\n');

        return string.Join('\n', all.Length <= lines ? all : all[^lines..]).TrimEnd();
    }
}

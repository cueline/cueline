namespace Cueline.Cli.Mcp;

/// <summary>A program to start, and the arguments that always come first.</summary>
/// <param name="File">The program.</param>
/// <param name="Prefix">Arguments placed before the command's own.</param>
internal sealed record ChildLauncher(string File, IReadOnlyList<string> Prefix)
{
    /// <summary>
    /// This same <c>cueline</c>, started again as a program of its own.
    /// <para>
    /// The server runs every command in a child process. Its own standard output is the protocol, so a
    /// command printing there would break it; a story's assembly loaded into the server would stay
    /// loaded, and on Windows locked, while the agent rebuilds it; and a child can be stopped when it
    /// runs too long. Started as the program that is running now — the installed tool's own launcher —
    /// or, when that is <c>dotnet</c> itself or a test host, as <c>dotnet Cueline.Cli.dll</c>.
    /// </para>
    /// </summary>
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage(
        "SingleFile", "IL3000:Avoid accessing Assembly file path when publishing as a single file",
        Justification = "Read only when running under dotnet; the standalone program is its own entry assembly and starts itself.")]
    public static ChildLauncher Cueline()
    {
        var running = Environment.ProcessPath;
        var cli = typeof(ChildLauncher).Assembly;

        if (running is not null
            && System.Reflection.Assembly.GetEntryAssembly() == cli
            && !Path.GetFileNameWithoutExtension(running).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            return new ChildLauncher(running, []);
        }

        return new ChildLauncher("dotnet", [cli.Location]);
    }
}

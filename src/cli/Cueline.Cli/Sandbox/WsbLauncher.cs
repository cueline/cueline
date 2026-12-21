using System.Text.RegularExpressions;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// Windows Sandbox through the <c>wsb</c> command line, Windows 11 24H2 and later: <c>wsb start</c>
/// with the configuration, <c>wsb connect</c> for the desktop the story is recorded on,
/// <c>wsb exec</c> to run the bootstrap, <c>wsb stop</c> at the end.
/// <para>
/// <c>wsb exec</c> needs a signed-in session — which is what <c>wsb connect</c> makes — and has no
/// way to hand back what the command printed. So it is asked again until the script's
/// <c>started</c> file appears, and the script's files, not exec's exit code, say how it went.
/// </para>
/// </summary>
internal sealed class WsbLauncher(ISandboxProcesses processes, string wsb = "wsb") : ISandboxLauncher
{
    private static readonly Regex Guid = new(
        "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}",
        RegexOptions.CultureInvariant);

    /// <summary>How long wsb may take to start, list or stop a Sandbox before Cueline stops waiting for it.</summary>
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(2);

    private Task<ProcessOutcome>? _exec;

    /// <summary>The id <c>wsb start</c> gave the Sandbox, once started.</summary>
    public string? Id { get; private set; }

    /// <inheritdoc />
    public string Name => "wsb";

    /// <inheritdoc />
    public bool CanStop => true;

    /// <summary>The first sandbox id in what <c>wsb</c> printed, or <c>null</c>.</summary>
    public static string? IdIn(string output) => Guid.Match(output ?? string.Empty) is { Success: true } m ? m.Value : null;

    /// <inheritdoc />
    public async Task<bool> AnyRunningAsync()
    {
        var listed = await processes.RunAsync(wsb, ["list", "--raw"], CommandTimeout);

        return IdIn(listed.Output) is not null;
    }

    /// <inheritdoc />
    public async Task LaunchAsync(WsbConfiguration configuration, string wsbPath)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var started = await processes.RunAsync(wsb, ["start", "--config", configuration.ToXml(indented: false)], CommandTimeout);

        Id = started.ExitCode == 0 ? IdIn(started.Output) : null;

        if (Id is null)
            throw new Render.RenderException(
                $"'wsb start' did not start a Sandbox (exit code {started.ExitCode}): {started.Output.Trim()}");

        // The window with the Sandbox's desktop: the story is recorded on it, and exec needs the
        // session it signs in.
        processes.Start(wsb, ["connect", "--id", Id]);
    }

    /// <inheritdoc />
    public Task KickAsync()
    {
        if (Id is null)
            return Task.CompletedTask;

        // One exec at a time: a run that is still going is the script, working.
        if (_exec is { IsCompleted: false })
            return Task.CompletedTask;

        _exec = processes.RunAsync(wsb, ["exec", "--id", Id, "-c", SandboxBootstrap.Command(closeWhenDone: false), "-r", "ExistingLogin"]);

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StopAsync()
    {
        if (Id is not null)
            await processes.RunAsync(wsb, ["stop", "--id", Id], CommandTimeout);
    }
}

namespace Cueline.Cli.Sandbox;

/// <summary>
/// Windows Sandbox before the <c>wsb</c> command line: <c>WindowsSandbox.exe</c> opened on the
/// <c>.wsb</c> file, whose logon command runs the bootstrap with <c>-CloseWhenDone</c>, so the
/// Sandbox shuts itself down when the story has played. Nothing on this machine can close it
/// earlier; when it has to stop, the person closes the window.
/// </summary>
internal sealed class ClassicLauncher(ISandboxProcesses processes, string program) : ISandboxLauncher
{
    /// <summary>The processes of a Sandbox that is open, by every name Windows has used for them.</summary>
    public static readonly string[] Processes = ["WindowsSandbox", "WindowsSandboxClient", "WindowsSandboxRemoteSession"];

    /// <inheritdoc />
    public string Name => "WindowsSandbox.exe";

    /// <inheritdoc />
    public bool CanStop => false;

    /// <inheritdoc />
    public Task<bool> AnyRunningAsync() => Task.FromResult(Processes.Any(processes.IsRunning));

    /// <inheritdoc />
    public Task LaunchAsync(WsbConfiguration configuration, string wsbPath)
    {
        processes.Start(program, [wsbPath]);

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task KickAsync() => Task.CompletedTask;

    /// <inheritdoc />
    public Task StopAsync() => Task.CompletedTask;
}

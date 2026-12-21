namespace Cueline.Cli.Sandbox;

/// <summary>Starts one Windows Sandbox, starts the bootstrap inside it, and closes it again.</summary>
internal interface ISandboxLauncher
{
    /// <summary>How it starts the Sandbox, for the output: <c>wsb</c> or <c>WindowsSandbox.exe</c>.</summary>
    string Name { get; }

    /// <summary>Whether it can close the Sandbox itself, or has to leave that to the bootstrap and the person.</summary>
    bool CanStop { get; }

    /// <summary>Whether a Sandbox is running already. Windows runs one at a time.</summary>
    Task<bool> AnyRunningAsync();

    /// <summary>Starts the Sandbox with this configuration, written to <paramref name="wsbPath"/> too.</summary>
    Task LaunchAsync(WsbConfiguration configuration, string wsbPath);

    /// <summary>
    /// Asks the Sandbox to run the bootstrap, if this launcher has to ask: called again every few
    /// seconds until the script says it has started, because the Sandbox takes a while to sign in.
    /// </summary>
    Task KickAsync();

    /// <summary>Closes the Sandbox, if it can.</summary>
    Task StopAsync();
}

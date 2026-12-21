namespace Cueline.Cli.Sandbox;

/// <summary>
/// Starting programs and asking which are running — the only things the launchers do to this machine.
/// Behind an interface so the protocol can be tested without Windows Sandbox: a test that really
/// started one would take over the screen of whoever ran it.
/// </summary>
internal interface ISandboxProcesses
{
    /// <summary>
    /// Runs a program to the end and hands back what it printed — or, past <paramref name="timeout"/>,
    /// stops it and fails.
    /// </summary>
    Task<ProcessOutcome> RunAsync(string program, IReadOnlyList<string> arguments, TimeSpan? timeout = null);

    /// <summary>Starts a program and does not wait for it.</summary>
    void Start(string program, IReadOnlyList<string> arguments);

    /// <summary>Whether a process of this name (without <c>.exe</c>) is running.</summary>
    bool IsRunning(string processName);
}

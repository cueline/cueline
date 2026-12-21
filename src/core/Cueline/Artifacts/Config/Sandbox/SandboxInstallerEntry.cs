namespace Cueline.Artifacts;

/// <summary>One installer run inside the Sandbox: <c>{ "path": "setup/app.msi", "args": "/quiet" }</c>.</summary>
internal sealed record SandboxInstallerEntry
{
    /// <summary>
    /// The installer on this machine: an <c>.exe</c>, an <c>.msi</c>, a PowerShell <c>.ps1</c> or a <c>.reg</c> file,
    /// relative to the project or absolute; <c>{assets}</c> and the other folders may be named.
    /// </summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>What the installer is given, so it installs without asking anything: <c>/quiet</c>, <c>/S</c>.</summary>
    public string? Args { get; init; }
}

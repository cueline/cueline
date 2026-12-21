namespace Cueline.Cli.Sandbox;

/// <summary>An installer to run inside the Sandbox.</summary>
/// <param name="HostPath">The installer on this machine.</param>
/// <param name="Args">What it is given, or <c>null</c>.</param>
internal sealed record SandboxInstaller(string HostPath, string? Args)
{
    /// <summary>What the copy in the staging folder is called: its place in the list, then its own name.</summary>
    public string StagedName(int index) => $"{index + 1:00}-{Path.GetFileName(HostPath)}";
}

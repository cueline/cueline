namespace Cueline.Cli.Sandbox;

/// <summary>A font file to install inside the Sandbox, for every user, before anything runs.</summary>
/// <param name="HostPath">The font file on this machine.</param>
/// <param name="Name">The name it is registered under: <c>Inter Bold (TrueType)</c>.</param>
internal sealed record SandboxFont(string HostPath, string Name)
{
    /// <summary>What the copy in the staging folder is called: the file's own name.</summary>
    public string StagedName => Path.GetFileName(HostPath);
}

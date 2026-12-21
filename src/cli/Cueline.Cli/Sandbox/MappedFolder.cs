namespace Cueline.Cli.Sandbox;

/// <summary>One host folder shared with the Sandbox.</summary>
/// <param name="HostFolder">The folder on this machine. It has to exist, or the Sandbox does not start.</param>
/// <param name="SandboxFolder">Where it appears inside the Sandbox: an absolute path, made when missing.</param>
/// <param name="ReadOnly">Whether the Sandbox may only read it.</param>
internal sealed record MappedFolder(string HostFolder, string SandboxFolder, bool ReadOnly);

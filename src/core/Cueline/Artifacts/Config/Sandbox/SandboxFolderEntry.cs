namespace Cueline.Artifacts;

/// <summary>
/// One folder of this machine shared with the Sandbox:
/// <c>{ "host": "C:\\Data\\Source", "sandbox": null, "write": false }</c>.
/// </summary>
internal sealed record SandboxFolderEntry
{
    /// <summary>
    /// The folder on this machine, relative to the project or absolute; <c>{assets}</c> and the other
    /// folders may be named. It has to exist.
    /// </summary>
    public string Host { get; init; } = string.Empty;

    /// <summary>
    /// Where it appears inside the Sandbox: an absolute Windows path. Left out or <c>null</c>, the same
    /// path as on this machine.
    /// </summary>
    public string? Sandbox { get; init; }

    /// <summary>Whether the Sandbox may write to it. Off: shared read-only, so nothing inside changes it.</summary>
    public bool Write { get; init; }
}

namespace Cueline.Cli.Sandbox;

/// <summary>Whether the Windows Sandbox feature is switched on, as Windows reports it.</summary>
internal enum SandboxFeature
{
    /// <summary>Windows would not say.</summary>
    Unknown,

    /// <summary>On.</summary>
    Enabled,

    /// <summary>There, and off.</summary>
    Disabled,

    /// <summary>Not offered at all — Windows Home, say.</summary>
    Absent,
}

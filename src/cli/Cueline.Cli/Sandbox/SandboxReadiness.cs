namespace Cueline.Cli.Sandbox;

/// <summary>
/// What this machine needs for <c>cueline render --isolated</c>, as <c>cueline doctor</c> reads it.
/// </summary>
/// <param name="Edition">The Windows edition's id — <c>Professional</c>, <c>Core</c> — or <c>null</c> when unknown.</param>
/// <param name="Feature">Whether <c>Containers-DisposableClientVM</c> is switched on.</param>
/// <param name="Virtualization">Whether virtualization is on (a hypervisor is running, or the firmware allows one), or <c>null</c> when unknown.</param>
/// <param name="Wsb">Where the <c>wsb</c> command line is, or <c>null</c> when Windows has none.</param>
/// <param name="Classic">Where <c>WindowsSandbox.exe</c> is, or <c>null</c>.</param>
internal sealed record SandboxReadiness(string? Edition, SandboxFeature Feature, bool? Virtualization, string? Wsb, string? Classic)
{
    /// <summary>Whether reading the edition from the registry was refused, as a sandbox does.</summary>
    public bool EditionBlocked { get; init; }

    /// <summary>
    /// Whether the edition runs Windows Sandbox: Pro, Enterprise and Education (and their variants) do,
    /// Home (<c>Core…</c>) does not; anything else is unknown.
    /// </summary>
    public bool? EditionSupported => Edition switch
    {
        null => null,
        _ when Edition.StartsWith("Core", StringComparison.OrdinalIgnoreCase) => false,
        _ when Edition.StartsWith("Professional", StringComparison.OrdinalIgnoreCase)
            || Edition.StartsWith("Enterprise", StringComparison.OrdinalIgnoreCase)
            || Edition.StartsWith("Education", StringComparison.OrdinalIgnoreCase)
            || Edition.StartsWith("IoTEnterprise", StringComparison.OrdinalIgnoreCase) => true,
        _ => null,
    };
}

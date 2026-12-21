namespace Cueline.Cli.Commands;

/// <summary>One change to a project's package references, as it is shown before it is made.</summary>
/// <param name="FromId">The package referenced now, or <c>null</c> for a reference that is added.</param>
/// <param name="FromVersion">Its version now.</param>
/// <param name="Id">The package referenced afterwards.</param>
/// <param name="Version">Its version afterwards.</param>
internal sealed record PackageChange(string? FromId, string? FromVersion, string Id, string Version)
{
    /// <summary>One line: <c>+ Cueline.Playwright.XUnit 1.0.0</c>, <c>~ xunit 2.9.3 -> xunit.v3.mtp-off 4.0.4</c>.</summary>
    public override string ToString() => FromId is null
        ? $"+ {Id} {Version}"
        : string.Equals(FromId, Id, StringComparison.OrdinalIgnoreCase)
            ? $"~ {Id} {FromVersion} -> {Version}"
            : $"~ {FromId} {FromVersion} -> {Id} {Version}";
}

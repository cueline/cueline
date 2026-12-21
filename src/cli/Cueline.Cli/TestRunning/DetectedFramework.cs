namespace Cueline.Cli;

/// <summary>The test framework a project was found to use, and the package that says so.</summary>
/// <param name="Framework">The framework, as <c>cueline init</c> names them.</param>
/// <param name="XUnit">For xUnit, which one; <c>null</c> for the others.</param>
/// <param name="Package">The package reference it was read from.</param>
/// <param name="Version">That package's version, as written, or <c>null</c>.</param>
internal sealed record DetectedFramework(TestFramework Framework, XUnitGeneration? XUnit, string Package, string? Version)
{
    /// <summary>How it is named to a person: "xUnit v2 (xunit 2.9.3)".</summary>
    public override string ToString()
    {
        var name = XUnit == XUnitGeneration.V2 ? "xUnit v2" : Framework.DisplayName();

        return $"{name} ({Package}{(Version is { Length: > 0 } v ? " " + v : string.Empty)})";
    }
}

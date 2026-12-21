namespace Cueline.Cli;

/// <summary>Which xUnit a project is on: the two are different packages, and Cueline.Playwright.XUnit needs v3.</summary>
internal enum XUnitGeneration
{
    /// <summary>xUnit.net v2 — the <c>xunit</c> package, which Visual Studio's template still gives.</summary>
    V2,

    /// <summary>xUnit.net v3 — <c>xunit.v3</c>, <c>xunit.v3.mtp-off</c> and the rest.</summary>
    V3,
}

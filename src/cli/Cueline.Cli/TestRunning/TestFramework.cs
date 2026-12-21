namespace Cueline.Cli;

/// <summary>The test framework a project made by <c>cueline init</c> is written for.</summary>
public enum TestFramework
{
    /// <summary>xUnit v3 — the default, and the one most .NET projects use.</summary>
    XUnit,

    /// <summary>NUnit, through the <c>Cueline.*.NUnit</c> adapters.</summary>
    NUnit,

    /// <summary>MSTest, through the <c>Cueline.*.MSTest</c> adapters.</summary>
    MSTest,
}

namespace Cueline.Cli;

/// <summary>Reads the framework named on the command line.</summary>
internal static class TestFrameworks
{
    /// <summary>The framework named, or xUnit when none is.</summary>
    public static TestFramework Parse(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        null or "" or "xunit" => TestFramework.XUnit,
        "nunit" => TestFramework.NUnit,
        "mstest" => TestFramework.MSTest,
        _ => throw new CuelineException($"'{name}' is not a test framework cueline init knows. Use xunit, nunit or mstest."),
    };

    /// <summary>How the framework is named to a person: "xUnit v3", "NUnit", "MSTest".</summary>
    public static string DisplayName(this TestFramework framework) => framework switch
    {
        TestFramework.NUnit => "NUnit",
        TestFramework.MSTest => "MSTest",
        _ => "xUnit v3",
    };
}

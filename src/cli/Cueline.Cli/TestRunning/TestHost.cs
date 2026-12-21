namespace Cueline.Cli;

/// <summary>How a built test assembly wants to be run.</summary>
internal enum TestHost
{
    /// <summary>
    /// Through <c>dotnet test &lt;assembly&gt;</c>, which is VSTest: NUnit with NUnit3TestAdapter,
    /// MSTest with its adapter, xUnit on <c>xunit.v3.mtp-off</c>.
    /// </summary>
    VSTest,

    /// <summary>
    /// An xUnit v3 test application on Microsoft.Testing.Platform — plain <c>xunit.v3</c> 4.x. Run
    /// as the program it is, with xUnit's own filter.
    /// </summary>
    XUnitApplication,

    /// <summary>
    /// Any other Microsoft.Testing.Platform test application — MSTest or NUnit with their runner
    /// switched on. Run as the program it is, with the platform's <c>--filter</c>.
    /// </summary>
    TestingPlatformApplication,
}

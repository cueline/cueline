using System.Diagnostics;

using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// The whole path the tutorial film takes, for real: the SDK's xUnit template, then
/// <c>cueline init</c> in it, then <c>dotnet build</c>.
/// <para>
/// It needs the Cueline packages of this build in a local feed, named by
/// <c>PACKED_CUELINE_FEED</c>, and nuget.org for the rest, so it says it skipped anywhere else; CI sets
/// no such feed, so it is run by hand. Nothing here asks the network for the template itself: it comes
/// with the SDK, and a machine whose SDK has none skips too.
/// </para>
/// <para>
/// <c>cueline init</c> writes the version of the Cueline.Cli the test runs, so the packages and this
/// test project are built with one version the NuGet cache does not hold yet (say 2.0.0-local.&lt;time&gt;):
/// </para>
/// <code>
/// dotnet pack Cueline.slnx -c Release -p:Version=&lt;version&gt; --output &lt;feed&gt;
/// dotnet build test/unit/Cueline.Tests.Unit.csproj -c Release -p:Version=&lt;version&gt;
/// PACKED_CUELINE_FEED=&lt;feed&gt; dotnet test test/unit/Cueline.Tests.Unit.csproj -c Release --no-build --filter "FullyQualifiedName~InitExistingEndToEndTests"
/// </code>
/// </summary>
public sealed class InitExistingEndToEndTests : IDisposable
{
    /// <summary>The variable naming the folder the Cueline packages of this build were packed into.</summary>
    public const string FeedVariable = "PACKED_CUELINE_FEED";

    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: the main tutorial starts from the project Visual Studio's xUnit template makes, adds
    /// Cueline with 'cueline init' and builds it. Unit tests can say what init writes; only a real
    /// 'dotnet build' says that what it writes — xUnit switched to v3, the packages, the example story
    /// in the project's namespace — compiles, with no warning.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_xunit_template_with_cueline_added_builds()
    {
        var feed = Environment.GetEnvironmentVariable(FeedVariable);

        Assert.SkipWhen(string.IsNullOrWhiteSpace(feed) || !Directory.Exists(feed), $"{FeedVariable} names no folder of packed Cueline packages.");

        var folder = Path.Combine(root, "Shop.Tests");

        Directory.CreateDirectory(folder);

        var (made, said) = await DotnetAsync(folder, "new", "xunit", "--framework", "net10.0", "--no-restore", "--name", "Shop.Tests", "--output", folder);

        Assert.SkipWhen(made != 0, $"The SDK on this machine has no xUnit template: {said}");

        File.WriteAllText(Path.Combine(folder, "nuget.config"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <clear />
                <add key="local" value="{feed}" />
                <add key="nuget" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
            </configuration>
            """);

        var output = new StringWriter();
        var exit = Init.Start(folder, null, null, null, yes: true, new Terminal(new StringReader(string.Empty), output, interactive: false));

        Assert.True(exit == 0, output.ToString());
        Assert.Contains("\"xunit.v3.mtp-off\"", File.ReadAllText(Path.Combine(folder, "Shop.Tests.csproj")));

        var (built, log) = await DotnetAsync(folder, "build", "-warnaserror");

        Assert.True(built == 0, log);
    }

    private static async Task<(int Exit, string Output)> DotnetAsync(string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;

        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        return (process.ExitCode, await output + await error);
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}

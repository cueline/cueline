using System.Diagnostics;
using System.IO.Compression;

namespace Cueline.Tests;

/// <summary><c>tools/release/check-licences.ps1</c>, which the release runs before anything is published.</summary>
public sealed class CheckLicencesTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public CheckLicencesTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => _temp.Dispose();

    /// <summary>
    /// Why: a package carrying others' code would be published without their licences.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_package_without_its_licence_files_fails_the_check()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Run with Windows PowerShell.");

        using (var zip = ZipFile.Open(Path.Combine(_temp, "cueline-1.0.0-win-x64.zip"), ZipArchiveMode.Create))
        {
            using var writer = new StreamWriter(zip.CreateEntry("cueline-1.0.0-win-x64/cueline.exe").Open());
            writer.Write("program");
        }

        var start = new ProcessStartInfo("powershell") { RedirectStandardError = true, RedirectStandardOutput = true };

        foreach (var argument in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(SourceTree.Root, "tools", "release", "check-licences.ps1"), "-Path", _temp.Path })
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.NotEqual(0, process.ExitCode);
        Assert.Contains("Missing licence files", await errors, StringComparison.Ordinal);
    }
}

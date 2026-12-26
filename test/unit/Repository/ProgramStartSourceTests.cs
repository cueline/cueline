using System.Text.RegularExpressions;

namespace Cueline.Tests;

/// <summary>Where the source starts other programs.</summary>
public sealed class ProgramStartSourceTests
{
    // Each file that may start a program itself, and what in it keeps the current folder out of the search.
    // A new place is added here only on purpose.
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.Ordinal)
    {
        ["core/Cueline/ProgramStart.cs"] = "Resolve(start)",
        ["core/Cueline/Recording/Takes/ScreencastRecording.cs"] = "ProgramStart.Resolve(",
        ["cli/Cueline.Cli/Commands/Render/Render.Playing.cs"] = "ContractRunner.Start(",
        ["cli/Cueline.Cli/Commands/Voices.cs"] = "UseShellExecute = true",
        ["cli/Cueline.Cli/Installers/BrowserStart.cs"] = "ProgramStart.Resolve(",
        ["cli/Cueline.Cli/Machine/InstalledFonts.cs"] = "ProgramStart.Resolve(",
        ["cli/Cueline.Cli/Mcp/Children/ChildProcess.cs"] = "ProgramStart.Resolve(",
        ["cli/Cueline.Cli/Mcp/Results/KeyWindow.cs"] = "UseShellExecute = true",
        ["cli/Cueline.Cli/TestRunning/ContractRunner.cs"] = "ProgramStart.Start(",
        ["desktop/Cueline.Desktop/Run/DesktopSession.cs"] = "LaunchFile(_options)",
    };

    /// <summary>
    /// Why: left to Windows, a program planted in the project's folder runs instead of the real one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Programs_are_started_only_where_their_file_is_resolved_first()
    {
        var src = Path.Combine(SourceTree.Root, "src");
        var starting = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(file => (Name: Path.GetRelativePath(src, file).Replace('\\', '/'), File: file))
            .Where(f => !f.Name.Contains("/obj/", StringComparison.Ordinal) && !f.Name.Contains("/bin/", StringComparison.Ordinal))
            .Select(f => (f.Name, Code: Regex.Replace(File.ReadAllText(f.File), @"(?m)^\s*//.*$", string.Empty)))
            .Where(f => Regex.IsMatch(f.Code, @"\bProcess\.Start\(|\bnew ProcessStartInfo\b"))
            .ToList();

        Assert.NotEmpty(starting);
        Assert.All(starting, f =>
        {
            Assert.True(Allowed.TryGetValue(f.Name, out var guard), $"{f.Name} starts a program; use ProgramStart");
            Assert.Contains(guard!, f.Code, StringComparison.Ordinal);
        });
    }
}

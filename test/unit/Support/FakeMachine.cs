using System.Runtime.InteropServices;

using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>
/// A machine for installer and doctor tests: says what is on the PATH and what starts as it is told,
/// records what would have been run, and runs nothing. Files are the real ones, under a test folder.
/// </summary>
internal sealed class FakeMachine(HostOs os) : IMachine
{
    public HostOs Os { get; } = os;

    public Architecture Architecture { get; init; } = Architecture.X64;

    public Dictionary<string, string> Variables { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> OnPath { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Starting { get; } = new(StringComparer.Ordinal);

    public List<(string Program, IReadOnlyList<string> Arguments)> Ran { get; } = [];

    public int ExitCode { get; init; }

    /// <summary>The fonts the machine says it has, or <c>null</c> for a machine that cannot be asked.</summary>
    public List<string>? InstalledFonts { get; init; }

    public IReadOnlyList<string>? Fonts() => InstalledFonts;

    /// <summary>The font files the machine says hold the fonts asked for, or <c>null</c> for a machine that cannot be asked.</summary>
    public List<FontFile>? FontFileList { get; init; }

    public IReadOnlyList<FontFile>? FontFiles(IReadOnlyList<string> families) => FontFileList;

    /// <summary>What the machine says about its desktop, or <c>null</c> for one with no Windows desktop.</summary>
    public DesktopReadiness? DesktopState { get; init; }

    public DesktopReadiness? Desktop() => DesktopState;

    public string? Environment(string name) => Variables.GetValueOrDefault(name);

    public string? Which(string program) => OnPath.GetValueOrDefault(program);

    public Task<bool> StartsAsync(string program) => Task.FromResult(Starting.Contains(program));

    public bool FolderExists(string path) => Directory.Exists(path);

    public IEnumerable<string> Find(string folder, string pattern)
        => Directory.Exists(folder) ? Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories) : [];

    public Task<int> RunAsync(string program, IReadOnlyList<string> arguments)
    {
        Ran.Add((program, arguments));

        return Task.FromResult(ExitCode);
    }
}

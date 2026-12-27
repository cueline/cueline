using System.Runtime.InteropServices;

using Cueline.Cli;
using Cueline.Cli.Installers;
using Cueline.Render.Speech;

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

    /// <summary>Whether reading the fonts is refused, as in an assistant's sandbox.</summary>
    public bool FontReadRefused { get; init; }

    public bool FontsBlocked() => FontReadRefused;

    /// <summary>What the machine says about Windows Sandbox, or <c>null</c> for one that is not Windows.</summary>
    public Cueline.Cli.Sandbox.SandboxReadiness? SandboxState { get; init; }

    public Task<Cueline.Cli.Sandbox.SandboxReadiness?> SandboxAsync() => Task.FromResult(SandboxState);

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

    /// <summary>What starting a browser says: <c>null</c> for one that starts.</summary>
    public string? BrowserError { get; init; }

    /// <summary>The browsers it was asked to start; none is started.</summary>
    public List<(BrowserEngine Engine, string Folder)> Launched { get; } = [];

    public Task<string?> StartBrowserAsync(BrowserEngine engine, string folder)
    {
        Launched.Add((engine, folder));

        return Task.FromResult(BrowserError);
    }

    /// <summary>The voices Windows says are installed, or <c>null</c> for a machine that cannot be asked.</summary>
    public List<VoiceInfo>? WindowsVoices { get; init; }

    public Task<IReadOnlyList<VoiceInfo>?> WindowsVoicesAsync()
        => WindowsVoicesError is { } error
            ? Task.FromException<IReadOnlyList<VoiceInfo>?>(error)
            : Task.FromResult<IReadOnlyList<VoiceInfo>?>(WindowsVoices);

    /// <summary>What listing the Windows voices fails with, or <c>null</c> when it does not.</summary>
    public Exception? WindowsVoicesError { get; init; }

    /// <summary>Why Cueline Voice cannot be used, or <c>null</c> when it runs; nothing is asked of it.</summary>
    public string? CuelineVoiceProblem { get; init; }

    public Task<string?> CuelineVoiceProblemAsync() => Task.FromResult(CuelineVoiceProblem);

    /// <summary>What Cueline Voice's requirements are checked against, or <c>null</c> for a machine that cannot be read.</summary>
    public Cueline.Cli.VoiceHardware? Hardware { get; init; }

    public Task<Cueline.Cli.VoiceHardware?> VoiceHardwareAsync() => Task.FromResult(Hardware);

    public Task<int> RunAsync(string program, IReadOnlyList<string> arguments)
    {
        Ran.Add((program, arguments));

        return Task.FromResult(ExitCode);
    }
}

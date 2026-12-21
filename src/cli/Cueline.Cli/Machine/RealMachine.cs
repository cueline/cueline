using System.Runtime.InteropServices;

using Cueline.Render;

namespace Cueline.Cli;

/// <summary>The machine the command is running on.</summary>
internal sealed class RealMachine : IMachine
{
    /// <inheritdoc />
    public HostOs Os { get; } =
        OperatingSystem.IsWindows() ? HostOs.Windows
        : OperatingSystem.IsMacOS() ? HostOs.MacOS
        : HostOs.Linux;

    /// <inheritdoc />
    public Architecture Architecture => RuntimeInformation.OSArchitecture;

    /// <inheritdoc />
    public string? Environment(string name) => global::System.Environment.GetEnvironmentVariable(name);

    /// <inheritdoc />
    public string? Which(string program)
    {
        var extensions = Os == HostOs.Windows
            ? (Environment("PATHEXT") ?? ".EXE;.CMD;.BAT").Split(';', StringSplitOptions.RemoveEmptyEntries)
            : [string.Empty];

        foreach (var folder in (Environment("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var extension in Path.HasExtension(program) ? [string.Empty] : extensions)
            {
                string candidate;

                try
                {
                    candidate = Path.Combine(folder.Trim('"'), program + extension.ToLowerInvariant());
                }
                catch (ArgumentException)
                {
                    // A PATH entry with characters no path may have. It cannot hold the program.
                    break;
                }

                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<bool> StartsAsync(string program)
    {
        try
        {
            await ExternalTool.ProbeAsync(program);

            return true;
        }
        catch (RenderException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public bool FolderExists(string path) => Directory.Exists(path);

    /// <inheritdoc />
    public DesktopReadiness? Desktop() => OperatingSystem.IsWindows() ? WindowsDesktop.Read() : null;

    /// <inheritdoc />
    public IReadOnlyList<string>? OcrLanguages() => Render.Scan.TextReaders.Languages();

    /// <inheritdoc />
    public IReadOnlyList<string>? Fonts() => InstalledFonts.OfThisMachine();

    /// <inheritdoc />
    public IReadOnlyList<FontFile>? FontFiles(IReadOnlyList<string> families) => InstalledFonts.FilesOfThisMachine(families);

    public async Task<Sandbox.SandboxReadiness?> SandboxAsync()
        => OperatingSystem.IsWindows() ? await Sandbox.WindowsSandboxProbe.ReadAsync(this, new Sandbox.RealSandboxProcesses()) : null;

    /// <inheritdoc />
    public IEnumerable<string> Find(string folder, string pattern)
    {
        if (!Directory.Exists(folder))
            return [];

        return Directory.EnumerateFiles(folder, pattern, new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        });
    }

    /// <inheritdoc />
    public async Task<int> RunAsync(string program, IReadOnlyList<string> arguments)
    {
        using var process = ProgramStart.Start(ProgramStart.For(program, arguments));

        await process.WaitForExitAsync();

        return process.ExitCode;
    }
}

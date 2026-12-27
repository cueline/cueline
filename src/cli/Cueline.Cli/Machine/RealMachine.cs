using System.Runtime.InteropServices;

using Cueline.Cli.Installers;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Cli;

/// <summary>The machine the command is running on.</summary>
internal sealed class RealMachine : IMachine
{
    private static readonly TimeSpan NvidiaSmiTimeout = TimeSpan.FromSeconds(10);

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
        // The same search a program is started by, so what is reported is what runs.
        if (Os == HostOs.Windows)
            return ProgramStart.Find(program, Environment("PATH"), Environment("PATHEXT"));

        foreach (var folder in (Environment("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            // An entry with characters no path may have simply holds nothing.
            var candidate = Path.Combine(folder.Trim('"'), program);

            if (File.Exists(candidate))
                return candidate;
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
    public Task<string?> StartBrowserAsync(BrowserEngine engine, string folder) => BrowserStart.TryAsync(engine, folder);

    /// <inheritdoc />
    public DesktopReadiness? Desktop() => OperatingSystem.IsWindows() ? WindowsDesktop.Read() : null;

    /// <inheritdoc />
    public IReadOnlyList<string>? OcrLanguages() => Render.Scan.TextReaders.Languages();

    /// <inheritdoc />
    public async Task<IReadOnlyList<VoiceInfo>?> WindowsVoicesAsync()
    {
        try
        {
            return await new WindowsSpeechEngine().ListVoicesAsync(null, CancellationToken.None);
        }
        catch (RenderException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public Task<string?> CuelineVoiceProblemAsync() => new CuelineVoiceEngine().ProblemAsync(CancellationToken.None);

    /// <inheritdoc />
    public async Task<VoiceHardware?> VoiceHardwareAsync()
    {
        string? graphics = null;
        long free = 0;

        // By its full path, never by name: Windows looks in the current folder first, and a project could
        // carry a program of that name.
        var smi = Path.Combine(global::System.Environment.SystemDirectory, "nvidia-smi.exe");

        try
        {
            using var patience = new CancellationTokenSource(NvidiaSmiTimeout);

            if (OperatingSystem.IsWindows() && File.Exists(smi))
                graphics = await ExternalTool.RunAsync(
                    smi, ["--query-gpu=name,memory.total,compute_cap,driver_version", "--format=csv,noheader"], null, patience.Token);
        }
        catch (Exception ex) when (ex is RenderException or OperationCanceledException)
        {
            // No NVIDIA card or driver: the answer is that there is none.
        }

        try
        {
            // The drive the installer writes to, which CUELINE_VOICE_DATA can move.
            if (CuelineVoiceEngine.DataFolder(Environment) is { } data)
                free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(data))!).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // A disk that cannot be asked is taken as full: nothing is suggested on a guess.
        }

        return new VoiceHardware(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, free, graphics);
    }

    /// <inheritdoc />
    public IReadOnlyList<string>? Fonts() => InstalledFonts.OfThisMachine();

    /// <inheritdoc />
    public bool FontsBlocked() => InstalledFonts.RegistryBlocked();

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

using System.Globalization;
using System.Runtime.InteropServices;

using Cueline.Artifacts;
using Cueline.Render.Speech;

namespace Cueline.Cli;

/// <summary>
/// What this machine can offer to read a language. The default stays Piper: Cueline Voice is only ever
/// suggested, and the person or the agent decides.
/// </summary>
internal static class VoiceAdvisor
{
    private const long GiB = 1L << 30;

    // The sizes a person is told.
    private const int NamedMemoryGB = 16;
    private const int NamedVideoMemoryGB = 12;

    // A little under the named sizes: a machine sold with 16 GB, or a card with 12 GB, reports less.
    private const long MinimumMemory = 15 * GiB;
    private const int MinimumVideoMemoryMiB = 11_500;
    private const long MinimumFreeDisk = 11_000_000_000;
    private const int MinimumDriver = 580;
    private const double MinimumComputeCapability = 7.5;

    /// <summary>The system Cueline Voice needs.</summary>
    internal const string SystemNeed = "64-bit Windows on an Intel or AMD processor";

    /// <summary>The memory it needs.</summary>
    internal static string MemoryNeed { get; } = FormattableString.Invariant($"{NamedMemoryGB} GB of memory");

    /// <summary>The graphics card it needs.</summary>
    internal static string GraphicsNeed { get; } = FormattableString.Invariant(
        $"NVIDIA graphics card with {NamedVideoMemoryGB} GB of video memory, compute capability {MinimumComputeCapability} or higher");

    /// <summary>The graphics driver it needs.</summary>
    internal static string DriverNeed { get; } = FormattableString.Invariant($"driver {MinimumDriver} or newer");

    /// <summary>The free disk space its installation needs.</summary>
    internal static string DiskNeed { get; } =
        FormattableString.Invariant($"{MinimumFreeDisk / 1_000_000_000} GB of free disk space");

    /// <summary>The advice for <paramref name="language"/> on <paramref name="machine"/>.</summary>
    public static async Task<VoiceAdvice> AdviseAsync(IMachine machine, Language language)
    {
        ArgumentNullException.ThrowIfNull(machine);

        var spoken = language.Primary is "pl" or "en";
        var installed = IsInstalled(machine);
        var shortfall = installed || !spoken ? null : Shortfall(machine, await machine.VoiceHardwareAsync());

        var (suggestion, reason, voiceWhy) =
            !spoken ? (null, $"Cueline Voice reads Polish and English only, so Piper for '{language}'", "reads Polish and English only")
            : installed ? (CloudEngines.CuelineVoice,
                "Cueline Voice is installed: you could use it; Piper stays the default",
                $"installed; {CuelineVoiceEngine.StartIt} before a render")
            : shortfall is null ? (CloudEngines.CuelineVoice,
                $"you could install Cueline Voice ({CuelineVoiceEngine.InstallIt}; {CuelineVoiceEngine.Download}), this machine can run it; Piper stays the default",
                $"not installed; this machine meets its requirements: {CuelineVoiceEngine.InstallIt} ({CuelineVoiceEngine.Download})")
            : ((string?)null, $"Piper (Cueline Voice cannot be offered: {shortfall})", $"not installed, and {shortfall}");

        return new VoiceAdvice(
            language.Value,
            "piper",
            VoiceChoices.Suggest("piper", language),
            suggestion,
            reason,
            VoiceChoices.Caution("piper", VoiceChoices.Suggest("piper", language)),
            [
                new("piper", true, "the default: free, offline, no account"),
                new(CloudEngines.CuelineVoice, spoken && installed, voiceWhy),
                new("azure, elevenlabs, google, openai", false,
                    "only when the person asks for a specific voice or the best quality: each needs a key (connect_voice)"),
                new(CloudEngines.Windows, machine.Os == HostOs.Windows,
                    machine.Os == HostOs.Windows ? "never a first choice. " + WindowsSpeechEngine.PublishingNotice : "Windows only"),
            ]);
    }

    /// <summary>Whether Cueline Voice's data folder holds the file it writes when it has been started.</summary>
    private static bool IsInstalled(IMachine machine)
    {
        var folder = CuelineVoiceEngine.DataFolder(machine.Environment);

        return folder is not null && File.Exists(Path.Combine(folder, CuelineVoiceEngine.ServerFile));
    }

    /// <summary>The first requirement of Cueline Voice this machine misses, or <c>null</c> when it meets them all.</summary>
    private static string? Shortfall(IMachine machine, VoiceHardware? hardware)
    {
        if (machine.Os != HostOs.Windows || machine.Architecture != Architecture.X64)
            return $"it needs {SystemNeed}";

        if (hardware is null)
            return "this machine's hardware could not be read";

        if (hardware.MemoryBytes < MinimumMemory)
            return $"it needs {MemoryNeed}";

        if (!(hardware.NvidiaSmi ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries).Any(Enough))
            return $"it needs an {GraphicsNeed} and {DriverNeed}";

        return hardware.FreeDiskBytes < MinimumFreeDisk ? $"it needs {DiskNeed} to install" : null;
    }

    /// <summary>A line of <c>nvidia-smi</c>: name, memory.total ("12227 MiB"), compute_cap, driver_version.</summary>
    private static bool Enough(string line)
    {
        var fields = line.Split(',', StringSplitOptions.TrimEntries);

        return fields.Length >= 4
            && int.TryParse(fields[^3].Split(' ')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var memory)
            && double.TryParse(fields[^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var capability)
            && int.TryParse(fields[^1].Split('.')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var driver)
            && memory >= MinimumVideoMemoryMiB
            && capability >= MinimumComputeCapability
            && driver >= MinimumDriver;
    }
}

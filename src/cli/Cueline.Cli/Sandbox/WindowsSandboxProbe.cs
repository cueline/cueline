using System.Globalization;
using System.Runtime.Versioning;

using Microsoft.Win32;

namespace Cueline.Cli.Sandbox;

/// <summary>
/// Reads <see cref="SandboxReadiness"/> from this machine, changing nothing: the edition from the
/// registry, the feature and virtualization from WMI through PowerShell — <c>Win32_OptionalFeature</c>
/// answers without administrator rights, where <c>Get-WindowsOptionalFeature</c> refuses.
/// </summary>
internal static class WindowsSandboxProbe
{
    /// <summary>The optional feature that is Windows Sandbox.</summary>
    public const string FeatureName = "Containers-DisposableClientVM";

    /// <summary>What switches the feature on: for the person to run, as administrator. Cueline never runs it.</summary>
    public const string EnableCommand = "Enable-WindowsOptionalFeature -Online -FeatureName Containers-DisposableClientVM -All";

    /// <summary>The PowerShell that reads the feature's state and whether virtualization is on, one value per line.</summary>
    internal const string Query =
        "$f = Get-CimInstance Win32_OptionalFeature -Filter \"Name='" + FeatureName + "'\"; " +
        "if ($f) { $f.InstallState } else { 'absent' }; " +
        "$h = (Get-CimInstance Win32_ComputerSystem).HypervisorPresent; " +
        "$v = @(Get-CimInstance Win32_Processor | ForEach-Object { $_.VirtualizationFirmwareEnabled }); " +
        "if ($h -or ($v -contains $true)) { 'on' } elseif ($v -contains $false) { 'off' } else { 'unknown' }";

    /// <summary>Where <c>WindowsSandbox.exe</c> is, or <c>null</c>: in System32, or on the PATH.</summary>
    public static string? Classic(IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        var windows = machine.Environment("SystemRoot") ?? machine.Environment("windir");

        if (windows is not null && File.Exists(Path.Combine(windows, "System32", "WindowsSandbox.exe")))
            return Path.Combine(windows, "System32", "WindowsSandbox.exe");

        return machine.Which("WindowsSandbox");
    }

    /// <summary>Looks, on this Windows machine.</summary>
    [SupportedOSPlatform("windows")]
    public static async Task<SandboxReadiness> ReadAsync(IMachine machine, ISandboxProcesses processes)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(processes);

        var editionRead = SystemRead.TryRead(
            () =>
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");

                return key?.GetValue("EditionID") as string;
            },
            out var edition);

        var (feature, virtualization) = (SandboxFeature.Unknown, (bool?)null);

        try
        {
            var answer = await processes.RunAsync(
                ProgramStart.WindowsPowerShell, ["-NoProfile", "-NonInteractive", "-Command", Query]);

            if (answer.ExitCode == 0)
                (feature, virtualization) = ParseQuery(answer.Output);
        }
        catch (CuelineException)
        {
            // No PowerShell to ask: both stay unknown, and doctor says so.
        }

        return new SandboxReadiness(edition, feature, virtualization, machine.Which("wsb"), Classic(machine))
        {
            EditionBlocked = !editionRead,
        };
    }

    /// <summary>Reads what <see cref="Query"/> printed: the feature's install state (1 on, 2 off, 3 absent) and on/off/unknown.</summary>
    public static (SandboxFeature Feature, bool? Virtualization) ParseQuery(string output)
    {
        var lines = (output ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var feature = lines.ElementAtOrDefault(0) switch
        {
            "absent" => SandboxFeature.Absent,
            { } state when int.TryParse(state, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n switch
            {
                1 => SandboxFeature.Enabled,
                2 => SandboxFeature.Disabled,
                3 => SandboxFeature.Absent,
                _ => SandboxFeature.Unknown,
            },
            _ => SandboxFeature.Unknown,
        };

        var virtualization = lines.ElementAtOrDefault(1) switch
        {
            "on" => true,
            "off" => (bool?)false,
            _ => null,
        };

        return (feature, virtualization);
    }
}

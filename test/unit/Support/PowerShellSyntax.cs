using System.Diagnostics;

namespace Cueline.Tests;

/// <summary>
/// PowerShell's own parser, for the tests that check a generated script is valid PowerShell: the text
/// checks elsewhere would pass a syntax error that fails only inside a real Sandbox.
/// </summary>
internal static class PowerShellSyntax
{
    /// <summary>The PowerShell on the PATH, pwsh before Windows PowerShell; null where there is none.</summary>
    public static string? Shell() => new[] { "pwsh", "powershell" }.FirstOrDefault(OnPath);

    /// <summary>
    /// Parses the script at <paramref name="script"/> with <paramref name="shell"/> and runs nothing. The
    /// exit code is the number of errors found, and what was said is their messages.
    /// </summary>
    public static async Task<(int ExitCode, string Said)> ParseAsync(string shell, string script, CancellationToken cancellation)
    {
        var start = new ProcessStartInfo(shell) { RedirectStandardOutput = true, UseShellExecute = false };

        foreach (var argument in new[]
        {
            "-NoProfile", "-NonInteractive", "-Command",
            $"$e = $null; [System.Management.Automation.Language.Parser]::ParseFile('{script.Replace("'", "''", StringComparison.Ordinal)}', [ref]$null, [ref]$e) | Out-Null; " +
            "$e | ForEach-Object { $_.Message }; exit $e.Count",
        })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var said = await process.StandardOutput.ReadToEndAsync(cancellation);

        await process.WaitForExitAsync(cancellation);

        return (process.ExitCode, said);
    }

    private static bool OnPath(string program)
        => (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Any(folder => File.Exists(Path.Combine(folder, program)) || File.Exists(Path.Combine(folder, program + ".exe")));
}

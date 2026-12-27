using System.ComponentModel;
using System.Diagnostics;

using Cueline.Render;

namespace Cueline.Cli.Sandbox;

/// <summary>The real machine's processes.</summary>
internal sealed class RealSandboxProcesses : ISandboxProcesses
{
    /// <inheritdoc />
    public async Task<ProcessOutcome> RunAsync(string program, IReadOnlyList<string> arguments, TimeSpan? timeout = null)
    {
        var start = ProgramStart.For(program, arguments);
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.CreateNoWindow = true;

        using var process = ProgramStart.Start(start);

        // Both streams read at once, or a full pipe on one of them stops the process for good.
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();

        using var limit = timeout is { } span ? new CancellationTokenSource(span) : new CancellationTokenSource();

        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            ExternalTool.Stop(process);

            throw new CuelineException($"'{program} {(arguments is [var first, ..] ? first : null)}' did not finish within {timeout}.");
        }

        return new ProcessOutcome(process.ExitCode, await output + await errors);
    }

    /// <inheritdoc />
    public void Start(string program, IReadOnlyList<string> arguments)
    {
        using var process = ProgramStart.Start(ProgramStart.For(program, arguments));
    }

    /// <inheritdoc />
    public bool IsRunning(string processName)
    {
        Process[] found;

        try
        {
            found = Process.GetProcessesByName(processName);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Not taken as "none open": a run that went on could empty the folder a live Sandbox is writing to.
            throw new RenderException($"Cannot tell whether a Windows Sandbox is open already. {Commands.Doctor.BlockedHint}");
        }

        foreach (var process in found)
            process.Dispose();

        return found.Length > 0;
    }
}

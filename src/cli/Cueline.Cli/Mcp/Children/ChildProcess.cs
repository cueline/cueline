using System.Diagnostics;
using System.Text;

using Cueline.Render;

namespace Cueline.Cli.Mcp;

/// <summary>
/// Runs a command to the end, or until it runs too long or the agent cancels — and then stops it and
/// everything it started (a test run starts a browser).
/// </summary>
internal static class ChildProcess
{
    /// <summary>The variable that asks a child <c>cueline</c> to write UTF-8, whatever the console's code page.</summary>
    public const string Utf8VariableName = "CUELINE_UTF8_OUTPUT";

    /// <summary>Lines kept from the start of the output: what was run, and on what.</summary>
    private const int HeadLines = 200;

    /// <summary>Lines kept from the end: how it ended, which is what an agent acts on.</summary>
    private const int TailLines = 3000;

    /// <summary>How long the last lines may take to arrive once the process has exited.</summary>
    private static readonly TimeSpan Drain = TimeSpan.FromSeconds(5);

    /// <summary>Runs a command and returns what it did.</summary>
    /// <param name="launcher">The program.</param>
    /// <param name="arguments">Its arguments, after the launcher's own.</param>
    /// <param name="workingDirectory">Where it starts.</param>
    /// <param name="timeout">How long it may run.</param>
    /// <param name="line">Called with each line it prints, as it prints it, from either stream's thread; may be <c>null</c>.</param>
    /// <param name="cancellation">The agent's own cancellation.</param>
    public static async Task<ChildResult> RunAsync(
        ChildLauncher launcher,
        IEnumerable<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        Action<string>? line,
        CancellationToken cancellation)
    {
        var output = new ChildOutput(HeadLines, TailLines, line);
        var clock = Stopwatch.StartNew();

        using var process = new Process { StartInfo = StartInfo(launcher, arguments, workingDirectory), EnableRaisingEvents = true };
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Each stream says it has ended with a null line; only then is everything it printed taken.
        var outputEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var errorEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        process.Exited += (_, _) => exited.TrySetResult();
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null)
                outputEnded.TrySetResult();
            else
                output.Take(e.Data, fromStandard: true);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
                errorEnded.TrySetResult();
            else
                output.Take(e.Data, fromStandard: false);
        };

        ProgramStart.Resolve(process.StartInfo);

        if (!process.Start())
            throw new InvalidOperationException($"'{launcher.File}' could not be started.");

        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(timeout);

        var timedOut = false;

        try
        {
            // The exit itself, not the end of its output: something it left running may hold the
            // pipes open for good, and that is not this command still running.
            await exited.Task.WaitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            timedOut = !cancellation.IsCancellationRequested;

            Stop(process);

            if (cancellation.IsCancellationRequested)
            {
                output.Stop();

                throw;
            }
        }

        // The last lines arrive after the exit; waited for, but not for ever. A timed WaitForExit
        // does not wait for the output handlers, so the end of each stream is waited for itself.
        try
        {
            await Task.WhenAll(outputEnded.Task, errorEnded.Task).WaitAsync(Drain, CancellationToken.None);
        }
        catch (TimeoutException)
        {
            // Something it left running holds a pipe open: what arrived so far is what there is.
        }

        var (said, json) = output.Finish();

        return new ChildResult(timedOut || !process.HasExited ? -1 : process.ExitCode, said, json, timedOut, clock.Elapsed);
    }

    /// <summary>How the command is started: no window, no input, UTF-8 out, and no build server left holding its pipes.</summary>
    private static ProcessStartInfo StartInfo(ChildLauncher launcher, IEnumerable<string> arguments, string workingDirectory)
    {
        var start = new ProcessStartInfo(launcher.File)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,

            // A server started by an editor has no console; without this every command would open one.
            CreateNoWindow = true,
        };

        foreach (var argument in launcher.Prefix.Concat(arguments))
            start.ArgumentList.Add(argument);

        // Nobody is at a keyboard: standard input is closed below, so a command that would ask
        // something sees no terminal and asks nothing.
        start.Environment["DOTNET_NOLOGO"] = "true";
        start.Environment[Utf8VariableName] = "1";

        // A build server or MSBuild node left running would keep the output pipes open after the
        // command has finished, and the command would look as if it never ended.
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        start.Environment["UseSharedCompilation"] = "false";

        return start;
    }

    /// <summary>Stops the process and everything it started, and waits briefly for it to go.</summary>
    private static void Stop(Process process)
    {
        ExternalTool.Stop(process);
        process.WaitForExit(Drain);
    }
}

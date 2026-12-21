using System.Diagnostics;

using Cueline.Cli.Sandbox;

namespace Cueline.Tests;

/// <summary>The machine's own processes as the Sandbox commands start them: output, a time limit, and a program that is not there.</summary>
public sealed class RealSandboxProcessesTests
{
    private static (string Program, string[] Arguments) Echo(string text)
        => OperatingSystem.IsWindows() ? ("cmd.exe", ["/d", "/c", $"echo {text}"]) : ("/bin/sh", ["-c", $"echo {text}"]);

    private static (string Program, string[] Arguments) Waiting()
        => OperatingSystem.IsWindows() ? ("ping", ["-n", "30", "127.0.0.1"]) : ("sleep", ["30"]);

    /// <summary>Why: the Sandbox checks read what a program printed and its exit code, and nothing else.</summary>
    [Fact]
    public async Task A_program_that_ends_gives_its_exit_code_and_what_it_printed()
    {
        var (program, arguments) = Echo("sandbox-ok");

        var outcome = await new RealSandboxProcesses().RunAsync(program, arguments, TimeSpan.FromSeconds(30));

        Assert.Equal(0, outcome.ExitCode);
        Assert.Contains("sandbox-ok", outcome.Output, StringComparison.Ordinal);
    }

    /// <summary>Why: a check that hangs must end with the program stopped and a message naming it, not wait for ever.</summary>
    [Fact]
    public async Task A_program_past_its_time_is_stopped_and_named()
    {
        var (program, arguments) = Waiting();
        var clock = Stopwatch.StartNew();

        var error = await Assert.ThrowsAsync<CuelineException>(
            () => new RealSandboxProcesses().RunAsync(program, arguments, TimeSpan.FromMilliseconds(200)));

        Assert.Contains("did not finish within", error.Message, StringComparison.Ordinal);
        Assert.Contains(program, error.Message, StringComparison.Ordinal);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"It waited {clock.Elapsed} for a program it should have stopped.");
    }

    /// <summary>Why: a program missing from the machine is said in Cueline's words, not as a bare Win32 error.</summary>
    [Fact]
    public async Task A_program_that_is_not_there_is_said_so()
    {
        var error = await Assert.ThrowsAsync<CuelineException>(
            () => new RealSandboxProcesses().RunAsync("cueline-no-such-program-7f3a", [], TimeSpan.FromSeconds(5)));

        Assert.Contains("cueline-no-such-program-7f3a", error.Message, StringComparison.Ordinal);
        Assert.Contains("could not be started", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the time can run out just as the program ends by itself; ending a process that is already
    /// gone threw <see cref="InvalidOperationException"/> past the time-limit message.
    /// </summary>
    [Fact]
    public void Stopping_a_process_that_is_gone_does_not_throw()
    {
        using var gone = new Process();

        Assert.Null(Record.Exception(() => Cueline.Render.ExternalTool.Stop(gone)));
    }
}

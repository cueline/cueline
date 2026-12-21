using System.Diagnostics;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Starting a test run — <c>dotnet</c> for a .NET story, <c>"test.command"</c> for any other — when it
/// cannot be started: said in Cueline's words, never as a bare system error.
/// </summary>
public sealed class ContractRunnerStartTests : IDisposable
{
    private const string NoSuchProgram = "cueline-no-such-program-7f3a";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public ContractRunnerStartTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    /// <summary>Why: a machine without the .NET SDK got a Win32Exception; it is told what is missing and how to check.</summary>
    [Fact]
    public void A_missing_dotnet_is_said_with_what_to_do()
    {
        var start = new ProcessStartInfo(NoSuchProgram) { UseShellExecute = false, WorkingDirectory = _root };

        var error = Assert.Throws<RenderException>(() => ContractRunner.Start(start, "'dotnet'", Cueline.Cli.Commands.Render.DotnetMissing));

        Assert.StartsWith("'dotnet' could not be started: it is not on the PATH.", error.Message, StringComparison.Ordinal);
        Assert.Contains("cueline doctor", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a "test.cwd" that names no folder is the usual reason a test command cannot start; the folder is named.</summary>
    [Fact]
    public void A_missing_folder_is_named()
    {
        var test = new TestEntry { Command = "npm test", Cwd = "no-such-folder" };
        var start = ContractRunner.StartInfo(test, _root, new Dictionary<string, string>(), "a-story", null);

        var error = Assert.Throws<RenderException>(() => ContractRunner.Start(start, "\"npm test\"", "unused"));

        Assert.Contains("\"npm test\" could not be started", error.Message, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(_root, "no-such-folder"), error.Message, StringComparison.Ordinal);
        Assert.Contains("is not there", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a run that starts is handed back running, with nothing said.</summary>
    [Fact]
    public void A_run_that_starts_is_handed_back()
    {
        var test = new TestEntry { Command = "echo started" };
        var start = ContractRunner.StartInfo(test, _root, new Dictionary<string, string>(), "a-story", null);
        start.RedirectStandardOutput = true;

        using var process = ContractRunner.Start(start, "\"echo started\"", "unused");
        var said = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        Assert.Equal(0, process.ExitCode);
        Assert.Contains("started", said, StringComparison.Ordinal);
    }
}

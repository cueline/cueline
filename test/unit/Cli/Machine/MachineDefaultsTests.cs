using System.Runtime.InteropServices;

using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>What <see cref="IMachine"/> answers by itself for a machine that cannot tell.</summary>
public sealed class MachineDefaultsTests
{
    private sealed class BareMachine : IMachine
    {
        public HostOs Os => HostOs.Linux;

        public Architecture Architecture => Architecture.X64;

        public string? Environment(string name) => null;

        public string? Which(string program) => null;

        public Task<bool> StartsAsync(string program) => Task.FromResult(false);

        public bool FolderExists(string path) => false;

        public IEnumerable<string> Find(string folder, string pattern) => [];

        public Task<int> RunAsync(string program, IReadOnlyList<string> arguments) => Task.FromResult(0);
    }

    /// <summary>
    /// Why: doctor asks a machine about its desktop, OCR languages, sandbox and fonts; one that cannot
    /// say answers "unknown" — null — and doctor reports nothing rather than a wrong answer.
    /// </summary>
    [Fact]
    public async Task A_machine_that_cannot_tell_answers_unknown()
    {
        IMachine machine = new BareMachine();

        Assert.Null(machine.Desktop());
        Assert.Null(machine.OcrLanguages());
        Assert.Null(await machine.SandboxAsync());
        Assert.Null(machine.Fonts());
        Assert.Null(machine.FontFiles(["Segoe UI"]));
    }
}

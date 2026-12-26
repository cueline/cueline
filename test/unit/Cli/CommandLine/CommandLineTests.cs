using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>
/// Which command the arguments name, and the exit code: 0 for done, 1 for usage and for a problem in
/// the project — said as one sentence — and 2 only for a fault in Cueline itself.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed class CommandLineTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public CommandLineTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("--version")]
    [InlineData("-v")]
    public async Task Says_its_version(string flag)
    {
        using var console = new ConsoleCapture();

        Assert.Equal(0, await CommandLine.RunAsync([flag]));
        Assert.Equal(PackageVersion.Current, console.Out.Trim());
    }

    /// <summary>
    /// Why: a mistyped command is not done. The usage is printed so the person sees what there is,
    /// and the exit code says nothing was done, so a script does not carry on.
    /// </summary>
    [Theory]
    [InlineData]
    [InlineData("nonsense")]
    [InlineData("render")]
    public async Task Anything_it_does_not_know_prints_the_usage_and_fails(params string[] args)
    {
        using var console = new ConsoleCapture();

        Assert.Equal(1, await CommandLine.RunAsync(args));
        Assert.Contains("cueline init", console.Out, StringComparison.Ordinal);
        Assert.Contains("cueline render", console.Out, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a problem in the project is the person's to fix. It is said as one sentence that names
    /// what to do — not a stack trace, and not "this is a bug".
    /// </summary>
    [Fact]
    public async Task A_problem_in_the_project_is_one_sentence_and_exit_code_1()
    {
        using var console = new ConsoleCapture();

        Assert.Equal(1, await CommandLine.RunAsync(["stories", Path.Combine(_folder, "missing.dll")]));
        Assert.StartsWith("cueline: There is no assembly at", console.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("bug", console.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_cueline_json_that_cannot_mean_anything_is_named_and_exit_code_1()
    {
        File.WriteAllText(Path.Combine(_folder, "cueline.json"), """{ "languages": [""");

        using var console = new ConsoleCapture(_folder);

        Assert.Equal(1, await CommandLine.RunAsync(["describe"]));
        Assert.StartsWith("cueline: ", console.Error, StringComparison.Ordinal);
        Assert.Contains("is not valid JSON", console.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_installer_it_does_not_have_is_named()
    {
        using var console = new ConsoleCapture();

        Assert.Equal(1, await CommandLine.RunAsync(["install", "nonsense"]));
        Assert.Contains("does not know 'nonsense'", console.Error, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: someone asking how install works must not have a download started on them. The installer
    /// named does not exist, so a regression fails here without downloading anything.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("install", "--help")]
    [InlineData("install", "nonsense", "--help")]
    [InlineData("install", "nonsense", "-h")]
    public async Task Install_asked_for_help_prints_it_and_installs_nothing(params string[] args)
    {
        using var console = new ConsoleCapture();

        Assert.Equal(0, await CommandLine.RunAsync(args));
        Assert.Contains(CommandLine.Help, console.Out, StringComparison.Ordinal);
        Assert.Empty(console.Error);
    }

    /// <summary>
    /// Why: --help after any command says how it works and does none of it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("init")]
    [InlineData("render")]
    [InlineData("stories")]
    [InlineData("describe")]
    [InlineData("index")]
    [InlineData("mcp")]
    [InlineData("whats-new")]
    [InlineData("doctor")]
    [InlineData("install")]
    [InlineData("voices")]
    [InlineData("speak")]
    [InlineData("lexicon")]
    [InlineData("cut")]
    [InlineData("shoot")]
    [InlineData("poster")]
    [InlineData("scan")]
    public async Task Help_after_a_command_prints_it_and_does_nothing(string command)
    {
        var empty = Directory.CreateDirectory(Path.Combine(_folder, "empty")).FullName;
        using var console = new ConsoleCapture(empty);

        Assert.Equal(0, await CommandLine.RunAsync([command, "--help"]));
        Assert.Equal(0, await CommandLine.RunAsync([command, "-h"]));
        Assert.Contains("cueline", console.Out, StringComparison.Ordinal);
        Assert.Empty(console.Error);
        Assert.Empty(Directory.EnumerateFileSystemEntries(empty));
    }

    [Fact]
    public async Task An_unknown_command_is_named_on_stderr_and_fails()
    {
        using var console = new ConsoleCapture();

        Assert.Equal(1, await CommandLine.RunAsync(["frobnicate", "--help"]));
        Assert.Contains("unknown command 'frobnicate'", console.Error, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a person who does not program and starts 'cueline mcp' with no project is told the switch
    /// that makes one.
    /// </summary>
    [Fact]
    public async Task Mcp_without_a_project_names_the_beginner_switch()
    {
        using var console = new ConsoleCapture(_folder);

        Assert.Equal(1, await CommandLine.RunAsync(["mcp"]));
        Assert.Contains("cueline mcp --beginner", console.Error, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a story's name becomes a folder under the project's work folder. One that climbs out of it
    /// is the person's mistake, said as one sentence with exit code 1 — not a crash reported as a bug.
    /// </summary>
    [Theory]
    [InlineData("../evil")]
    [InlineData("..")]
    [InlineData("a/b")]
    public async Task A_story_name_that_is_not_a_name_is_refused_with_exit_code_1(string slug)
    {
        File.WriteAllText(Path.Combine(_folder, "cueline.json"), """{ "languages": ["en"] }""");

        using var console = new ConsoleCapture(_folder);

        Assert.Equal(1, await CommandLine.RunAsync(["render", "--story", slug]));
        Assert.StartsWith("cueline: ", console.Error, StringComparison.Ordinal);
        Assert.Contains(slug, console.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("bug", console.Error, StringComparison.OrdinalIgnoreCase);
    }
}

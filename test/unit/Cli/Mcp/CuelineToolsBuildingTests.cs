using Cueline.Cli.Mcp;

namespace Cueline.Tests;

/// <summary>
/// What the MCP tools make of a build or a command that ran before a render: the options it is built
/// with, the compiler's errors and the one sentence a failed command ended with.
/// </summary>
public sealed class CuelineToolsBuildingTests
{
    private static ChildResult Ran(string output, int exitCode = 1, bool timedOut = false)
        => new(exitCode, output, string.Empty, timedOut, TimeSpan.Zero);

    /// <summary>
    /// Why: only a folder laid out as <c>bin/&lt;configuration&gt;/&lt;framework&gt;/</c> says how the
    /// assembly was built; anything else is built as the project says, not with a guess.
    /// </summary>
    [Theory]
    [InlineData("BIN", "Debug", "net10.0-windows", true)]
    [InlineData("bin", "Release", "x64", false)]
    [InlineData("out", "Release", "net10.0", false)]
    public void Builds_with_the_folders_options_only_when_they_are_a_bin_folders(string bin, string configuration, string framework, bool read)
    {
        var dll = Path.Combine(Path.GetTempPath(), "Tests", bin, configuration, framework, "Tests.dll");

        var options = CuelineTools.BuildOptionsFor(dll);

        if (read)
            Assert.Equal(["-c", configuration, "-f", framework], options);
        else
            Assert.Empty(options);
    }

    [Fact]
    public void An_assembly_named_without_its_folders_is_built_as_the_project_says()
        => Assert.Empty(CuelineTools.BuildOptionsFor("Tests.dll"));

    /// <summary>
    /// Why: a project that does not restore or a toolchain that fails says so as MSBuild or fatal
    /// errors, and those stop the build as surely as the compiler's; a warning or a line that only
    /// talks about errors does not.
    /// </summary>
    [Fact]
    public void Picks_msbuild_and_fatal_errors_but_not_warnings_or_prose()
    {
        const string log =
            "MSBUILD : error MSB1009: Project file does not exist. [C:\\p\\P.csproj]\n" +
            "C:\\p\\A.cs(1,1): fatal error CS0001: The compiler crashed\n" +
            "Build FAILED with 2 error(s)\n" +
            "C:\\p\\B.cs(3,1): warning CS8019: Unnecessary using directive.\n";

        var errors = CuelineTools.BuildErrors(Ran(log));

        Assert.Equal(["MSBUILD : error MSB1009: Project file does not exist.", "C:\\p\\A.cs(1,1): fatal error CS0001: The compiler crashed"], errors);
    }

    /// <summary>
    /// Why: one mistake in a shared file can raise hundreds of errors; the agent gets the first thirty,
    /// enough to fix the cause without a reply it cannot read through.
    /// </summary>
    [Fact]
    public void Returns_at_most_thirty_errors()
    {
        var log = string.Join('\n', Enumerable.Range(1, 40).Select(n => $"C:\\p\\A.cs({n},1): error CS0103: The name 'x{n}' does not exist"));

        var errors = CuelineTools.BuildErrors(Ran(log));

        Assert.Equal(30, errors.Count);
        Assert.StartsWith("C:\\p\\A.cs(1,1)", errors[0], StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: Cueline says what went wrong in lines beginning "cueline:"; those are what the agent acts
    /// on, so they are the error — every one of them, and nothing of the noise around them.
    /// </summary>
    [Fact]
    public void A_failed_command_is_said_in_its_cueline_lines()
    {
        var run = Ran("playing step 3\n  cueline: step 3 found no 'Save' button.\nstack trace\ncueline: the film was not made.\n");

        Assert.Equal("cueline: step 3 found no 'Save' button. cueline: the film was not made.", CuelineTools.Error(run));
    }

    [Fact]
    public void A_failed_command_without_a_cueline_line_is_said_in_its_last_lines()
    {
        var run = Ran(string.Join('\n', Enumerable.Range(1, 15).Select(n => $"line {n}")) + "\n");

        Assert.Equal(string.Join('\n', Enumerable.Range(6, 10).Select(n => $"line {n}")), CuelineTools.Error(run));
    }

    /// <summary>Why: a command stopped at its time limit printed nothing that explains why it ended; the limit does.</summary>
    [Fact]
    public void A_command_past_its_time_limit_is_said_to_have_been_stopped()
        => Assert.Equal(
            "The command ran past its time limit and was stopped.",
            CuelineTools.Error(Ran("cueline: something", timedOut: true)));
}

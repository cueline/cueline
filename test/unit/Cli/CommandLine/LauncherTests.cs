using Cueline.Cli;

namespace Cueline.Tests;

public sealed class LauncherTests
{
    /// <summary>
    /// Why: after npx only a cueline command needs "npx" before it. The file cueline.json, prose that
    /// names the tool, a path and a line that already says npx must come out as they went in.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("run: cueline install ffmpeg", "run: npx --no-install cueline install ffmpeg")]
    [InlineData("'cueline doctor --fix' runs the cueline install commands", "'npx --no-install cueline doctor --fix' runs the npx --no-install cueline install commands")]
    [InlineData("  cueline render how-to-get-started", "  npx --no-install cueline render how-to-get-started")]
    [InlineData("  cueline doctor                        what is missing", "  npx --no-install cueline doctor       what is missing")]
    [InlineData("  cueline doctor  what is missing", "  npx --no-install cueline doctor  what is missing")]
    [InlineData("add \"test\" to cueline.json", "add \"test\" to cueline.json")]
    [InlineData("none of these is something cueline can install", "none of these is something cueline can install")]
    [InlineData("npx cueline doctor", "npx cueline doctor")]
    [InlineData("npx --no-install cueline doctor", "npx --no-install cueline doctor")]
    [InlineData("tools/cueline render", "tools/cueline render")]
    [InlineData("@cueline/cli render", "@cueline/cli render")]
    public void After_npx_only_cueline_commands_get_npx(string line, string typed)
    {
        Assert.Equal(typed, Launcher.Typed(line, Launcher.Npx));
        Assert.Equal(line, Launcher.Typed(line, null));
        Assert.Equal(line, Launcher.Typed(line, "run-script"));
    }

    /// <summary>
    /// Why: the .NET tool and the standalone program set nothing, and keep their terminal as it is.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Without_npx_the_terminal_is_the_same_one()
    {
        var terminal = new Terminal(TextReader.Null, new StringWriter(), interactive: false);

        Assert.Same(terminal, Launcher.For(terminal, null));
        Assert.Same(terminal, Launcher.For(terminal, "run-script"));
        Assert.Equal("cueline", Launcher.Command(null));
        Assert.Equal("npx --no-install cueline", Launcher.Command(Launcher.Npx));
    }

    /// <summary>
    /// Why: under npx every line a command writes — Write and WriteLine, a character at a time or a
    /// whole line — names its commands the way they are typed there, and a null line stays null.
    /// </summary>
    [Fact]
    public void Under_npx_everything_written_names_the_commands_as_typed()
    {
        var written = new StringWriter();
        var terminal = Launcher.For(new Terminal(TextReader.Null, written, interactive: false), Launcher.Npx).Out;

        terminal.Write("run cueline doctor");
        terminal.Write('.');
        terminal.Write((string?)null);
        terminal.WriteLine();
        terminal.WriteLine("then cueline render");
        terminal.WriteLine((string?)null);
        terminal.Flush();

        Assert.Equal(written.Encoding, terminal.Encoding);
        Assert.Equal($"run npx --no-install cueline doctor.{Environment.NewLine}then npx --no-install cueline render{Environment.NewLine}{Environment.NewLine}", written.ToString());
    }
}

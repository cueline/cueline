using System.ComponentModel;

namespace Cueline.Tests;

/// <summary>How every part of Cueline starts another program, and what it says when one cannot be started.</summary>
public sealed class ProgramStartTests
{
    private const string NoSuchProgram = "cueline-no-such-program-7f3a";

    /// <summary>
    /// Why: arguments are handed over one by one with no shell; a path with spaces or quotes in a
    /// project name must arrive as one argument, exactly as written.
    /// </summary>
    [Fact]
    public void Each_argument_is_passed_as_it_is_without_a_shell()
    {
        var start = ProgramStart.For("ffmpeg", ["-i", "C:\\My Films\\a \"b\".mp4", ""]);

        Assert.Equal("ffmpeg", start.FileName);
        Assert.False(start.UseShellExecute);
        Assert.Equal(["-i", "C:\\My Films\\a \"b\".mp4", ""], start.ArgumentList);
        Assert.Empty(start.Arguments);
    }

    /// <summary>Why: a program that is not there is a <see cref="CuelineException"/> naming it, never a bare system error.</summary>
    [Fact]
    public void A_missing_program_is_said_in_Cuelines_words()
    {
        var error = Assert.Throws<CuelineException>(() => ProgramStart.Start(ProgramStart.For(NoSuchProgram, [])));

        Assert.StartsWith($"'{NoSuchProgram}' could not be started: ", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: each caller says it its own way — the renderer with advice, the Sandbox with its own exception.</summary>
    [Fact]
    public void The_callers_own_failure_is_thrown_with_the_reason()
    {
        Exception? seen = null;

        var error = Assert.Throws<InvalidDataException>(() => ProgramStart.Start(
            ProgramStart.For(NoSuchProgram, []),
            ex =>
            {
                seen = ex;
                return new InvalidDataException("mine");
            }));

        Assert.Equal("mine", error.Message);
        Assert.IsType<Win32Exception>(seen);
    }

    /// <summary>Why: only the failures a caller names are start failures; anything else is a bug and passes through untouched.</summary>
    [Fact]
    public void Failures_the_caller_did_not_name_pass_through()
        => Assert.Throws<Win32Exception>(() => ProgramStart.Start(
            ProgramStart.For(NoSuchProgram, []),
            _ => new InvalidDataException("not this"),
            static ex => ex is InvalidOperationException));

    /// <summary>
    /// Why: "not on the PATH" is said only for a program that is not there; any other start failure of
    /// an installed program sent people to reinstall it.
    /// </summary>
    [Fact]
    public void Only_a_missing_file_counts_as_missing()
    {
        Assert.True(ProgramStart.IsMissing(new Win32Exception(2)));
        Assert.False(ProgramStart.IsMissing(new Win32Exception(206)));
        Assert.False(ProgramStart.IsMissing(new InvalidOperationException()));
        Assert.False(ProgramStart.IsMissing(null));
    }

    /// <summary>Why: a missing program really reports itself as missing on this machine, which the rule above relies on.</summary>
    [Fact]
    public void This_machine_reports_a_missing_program_as_missing()
    {
        Exception? seen = null;

        Assert.Throws<CuelineException>(() => ProgramStart.Start(ProgramStart.For(NoSuchProgram, []), ex =>
        {
            seen = ex;
            return new CuelineException("missing");
        }));

        Assert.True(ProgramStart.IsMissing(seen));
    }

    /// <summary>
    /// Why: ffmpeg and ffprobe are found on the PATH by their bare names, and a project's own ffmpeg path
    /// is turned into its ffprobe by the name alone; a path or an extension here would break both.
    /// </summary>
    [Fact]
    public void Ffmpeg_and_ffprobe_are_bare_names_one_word_apart()
    {
        Assert.Equal("ffmpeg", FfmpegCommands.Ffmpeg);
        Assert.Equal(FfmpegCommands.Ffprobe, FfmpegCommands.Ffmpeg.Replace("mpeg", "probe", StringComparison.Ordinal));
        Assert.DoesNotContain(Path.DirectorySeparatorChar, FfmpegCommands.Ffprobe);
    }
}

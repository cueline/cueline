using System.Text;

using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The one way the renderer runs ffmpeg, ffprobe and a project's own speech engine: what it reads
/// back, and what it says when the program is missing, cannot start or fails.
/// </summary>
public sealed class ExternalToolTests
{
    private const string NoSuchProgram = "cueline-no-such-program-7f3a";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A shell line for this machine: <c>cmd /d /c</c> on Windows, <c>sh -c</c> elsewhere.</summary>
    private static (string Command, string[] Arguments) Shell(string line)
        => OperatingSystem.IsWindows() ? ("cmd.exe", ["/d", "/c", line]) : ("/bin/sh", ["-c", line]);

    /// <summary>Why: a missing tool is the one case "not on the PATH" is true for, and the message says how to check.</summary>
    [Fact]
    public async Task A_missing_tool_is_said_to_be_not_on_the_PATH()
    {
        var error = await Assert.ThrowsAsync<RenderException>(() => ExternalTool.RunAsync(NoSuchProgram, [], null, Ct));

        Assert.StartsWith($"'{NoSuchProgram}' is not on the PATH.", error.Message, StringComparison.Ordinal);
        Assert.Contains("cueline doctor", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a program that is installed and still cannot start — most often a command line longer than
    /// Windows takes — was reported as "not on the PATH" and sent people to reinstall it.
    /// </summary>
    [Fact]
    public async Task A_command_line_too_long_is_not_called_missing()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows limits a command line to 32767 characters.");

        var argument = new string('a', 40_000);

        var error = await Assert.ThrowsAsync<RenderException>(() => ExternalTool.RunAsync("cmd.exe", [argument], null, Ct));

        Assert.DoesNotContain("not on the PATH", error.Message, StringComparison.Ordinal);
        Assert.Contains("could not be started (", error.Message, StringComparison.Ordinal);
        Assert.Contains($"Its command line is {argument.Length + 3 + "cmd.exe".Length} characters long.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a probe for a tool that is not there must fail the same readable way, before any render starts.</summary>
    [Fact]
    public async Task Probing_a_missing_tool_says_it_is_not_on_the_PATH()
    {
        var error = await Assert.ThrowsAsync<RenderException>(() => ExternalTool.ProbeAsync(NoSuchProgram));

        Assert.Contains("is not on the PATH", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a failed tool is reported with its exit code and its own words, which say why.</summary>
    [Fact]
    public async Task A_failing_tool_is_reported_with_its_exit_code_and_what_it_said()
    {
        var (command, arguments) = Shell("echo the-reason 1>&2 && exit 3");

        var error = await Assert.ThrowsAsync<RenderException>(() => ExternalTool.RunAsync(command, arguments, null, Ct));

        Assert.Contains("failed with exit code 3.", error.Message, StringComparison.Ordinal);
        Assert.Contains("It said: the-reason", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: narration goes in over standard input as UTF-8 without a byte order mark; letters outside
    /// ASCII must arrive as written, and nothing must come before them.
    /// </summary>
    [Fact]
    public async Task Input_arrives_on_standard_input_as_written()
    {
        // Both copy their input to their output byte for byte.
        var (command, arguments) = OperatingSystem.IsWindows() ? ("findstr.exe", new[] { "^" }) : ("cat", []);

        var said = await ExternalTool.RunAsync(command, arguments, "Zażółć \"a\" 'b'\n", Ct);

        Assert.Equal("Zażółć \"a\" 'b'", said.TrimEnd('\r', '\n'));
    }

    /// <summary>Why: pictures are read as bytes, never decoded as text, or a byte that is not a character is replaced.</summary>
    [Fact]
    public async Task Bytes_come_back_as_printed()
    {
        var (command, arguments) = Shell("echo abc");

        var bytes = await ExternalTool.RunBytesAsync(command, arguments, Ct);

        Assert.StartsWith("abc", Encoding.ASCII.GetString(bytes), StringComparison.Ordinal);
    }

    /// <summary>Why: frames are handed over whole, one size each; a frame of no size would never end.</summary>
    [Fact]
    public async Task Frames_need_a_size()
        => await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => ExternalTool.RunFramesAsync("unused", [], 0, _ => { }, Ct));

    /// <summary>Why: whole frames are counted and a short tail is dropped, not handed over half-filled.</summary>
    [Fact]
    public async Task Only_whole_frames_are_handed_over()
    {
        var (command, arguments) = Shell("echo abcdefg");
        var frames = new List<string>();

        var count = await ExternalTool.RunFramesAsync(command, arguments, 3, f => frames.Add(Encoding.ASCII.GetString(f.Span)), Ct);

        Assert.Equal(["abc", "def"], frames.Take(2));
        Assert.Equal(frames.Count, count);
    }

    /// <summary>Why: every outside program has all three streams redirected and no shell; pictures are never decoded as text.</summary>
    [Fact]
    public void Every_program_starts_redirected_and_without_a_shell()
    {
        var text = ExternalTool.StartInfo("ffmpeg", ["-i", "a b.mp4"], textOutput: true);
        var pixels = ExternalTool.StartInfo("ffmpeg", [], textOutput: false);

        Assert.False(text.UseShellExecute);
        Assert.True(text.RedirectStandardInput && text.RedirectStandardOutput && text.RedirectStandardError);
        Assert.Equal(["-i", "a b.mp4"], text.ArgumentList);
        Assert.Equal(Encoding.UTF8, text.StandardOutputEncoding);
        Assert.Equal(Encoding.UTF8, text.StandardErrorEncoding);
        Assert.Null(pixels.StandardOutputEncoding);
    }
}

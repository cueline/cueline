using Cueline.Cli.Mcp;

namespace Cueline.Tests;

/// <summary>What an MCP tool keeps of a child process's output: its first and last lines, and its standard output whole.</summary>
public sealed class ChildOutputTests
{
    [Fact]
    public void A_short_run_is_kept_whole_in_the_order_it_was_said()
    {
        var output = new ChildOutput(headLines: 2, tailLines: 2, line: null);

        output.Take("one", fromStandard: true);
        output.Take("two", fromStandard: false);
        output.Take("three", fromStandard: true);

        var (said, json) = output.Finish();

        Assert.Equal("one\ntwo\nthree\n", said);
        Assert.Equal("one\nthree\n", json);
    }

    /// <summary>
    /// Why: a long build or render says thousands of lines; the agent needs what was run and how it
    /// ended, and is told how much was left out between them rather than handed a cut it cannot see.
    /// </summary>
    [Fact]
    public void A_long_run_keeps_its_first_and_last_lines_and_counts_those_left_out()
    {
        var output = new ChildOutput(headLines: 2, tailLines: 3, line: null);

        foreach (var n in Enumerable.Range(1, 10))
            output.Take($"line {n}", fromStandard: false);

        var (said, json) = output.Finish();

        Assert.Equal("line 1\nline 2\n… 5 line(s) left out …\nline 8\nline 9\nline 10\n", said);
        Assert.Equal(string.Empty, json);
    }

    /// <summary>
    /// Why: the JSON a command writes is read whole, however long it is; only the lines shown to the
    /// agent are cut.
    /// </summary>
    [Fact]
    public void Standard_output_is_kept_whole_however_long_it_is()
    {
        var output = new ChildOutput(headLines: 1, tailLines: 1, line: null);

        foreach (var n in Enumerable.Range(1, 5))
            output.Take($"{{\"n\":{n}}}", fromStandard: true);

        var (_, json) = output.Finish();

        Assert.Equal("{\"n\":1}\n{\"n\":2}\n{\"n\":3}\n{\"n\":4}\n{\"n\":5}\n", json);
    }

    /// <summary>
    /// Why: lines are passed on to the agent's progress as they come, and not once the run is over or
    /// abandoned — a late line from a stream's thread must not report on a call already answered.
    /// </summary>
    [Fact]
    public void Lines_are_passed_on_until_the_run_is_stopped_and_still_kept_after()
    {
        var passed = new List<string>();
        var output = new ChildOutput(headLines: 10, tailLines: 10, passed.Add);

        output.Take("before", fromStandard: false);
        output.Stop();
        output.Take("after", fromStandard: true);

        var (said, json) = output.Finish();
        output.Take("finished", fromStandard: false);

        Assert.Equal(["before"], passed);
        Assert.Equal("before\nafter\n", said);
        Assert.Equal("after\n", json);
    }

    [Fact]
    public void A_run_that_said_nothing_is_one_empty_line()
    {
        var (said, json) = new ChildOutput(headLines: 2, tailLines: 2, line: null).Finish();

        Assert.Equal("\n", said);
        Assert.Equal(string.Empty, json);
    }
}

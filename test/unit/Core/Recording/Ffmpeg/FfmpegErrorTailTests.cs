namespace Cueline.Tests;

/// <summary>The last lines ffmpeg wrote to its error stream, kept to say why a recording failed.</summary>
public sealed class FfmpegErrorTailTests
{
    /// <summary>Why: the reason is at the end of what ffmpeg says; only the last lines are kept, oldest first.</summary>
    [Fact]
    public void Keeps_only_the_last_lines_in_order()
    {
        var tail = new FfmpegErrorTail(2);

        foreach (var line in new[] { "one", "two", "three" })
            tail.Add(line);

        Assert.Equal("two | three", tail.Join(" | "));
    }

    /// <summary>Why: empty lines carry no reason and must not push one out.</summary>
    [Fact]
    public void Empty_lines_are_not_kept()
    {
        var tail = new FfmpegErrorTail(1);

        tail.Add("the reason");
        tail.Add(string.Empty);
        tail.Add(null);

        Assert.False(tail.IsEmpty);
        Assert.Equal("the reason", tail.Join("\n"));
    }

    /// <summary>Why: a recording that failed without a word says so differently from one that said why.</summary>
    [Fact]
    public void Starts_empty()
    {
        var tail = new FfmpegErrorTail(5);

        Assert.True(tail.IsEmpty);
        Assert.Equal(string.Empty, tail.Join("\n"));
    }
}

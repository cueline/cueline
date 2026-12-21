using Cueline.Render;

namespace Cueline.Tests;

/// <summary>What ffprobe says about a film, read without a film.</summary>
public sealed class FilmProbeTests
{
    /// <summary>Why: a "What's new" film leaves out exactly the end slate the film was cut with, which the cutter wrote into its comment.</summary>
    [Theory]
    [InlineData($"{Cutter.TrailTag}1500", 1500)]
    [InlineData($"made by cueline; {Cutter.TrailTag}2400\n", 2400)]
    [InlineData("a comment of somebody else's", 0)]
    [InlineData($"{Cutter.TrailTag}", 0)]
    [InlineData("", 0)]
    public void Reads_the_end_slate_out_of_the_comment(string comment, int ms)
        => Assert.Equal(ms, FilmProbe.ReadTrail(comment));

    /// <summary>Why: the chapters come back in order with their titles, and a film with none, or a chapter without a title, still reads.</summary>
    [Fact]
    public void Reads_the_chapters_out_of_ffprobes_json()
    {
        var chapters = FilmProbe.ReadChapters("""
            { "chapters": [
                { "start_time": "0.000000", "end_time": "12.345000", "tags": { "title": "Intro" } },
                { "start_time": "12.345000", "end_time": "30.000000" }
            ] }
            """);

        Assert.Equal([("Intro", 0, 12_345), (string.Empty, 12_345, 30_000)], chapters);
        Assert.Empty(FilmProbe.ReadChapters(string.Empty));
        Assert.Empty(FilmProbe.ReadChapters("""{ "chapters": "none" }"""));
    }
}

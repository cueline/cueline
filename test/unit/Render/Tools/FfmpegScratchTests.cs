using Cueline.Render;

namespace Cueline.Tests;

/// <summary>The files one ffmpeg run reads beside its command line, and that they do not outlive it.</summary>
public sealed class FfmpegScratchTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task A_short_graph_goes_on_the_command_line_and_writes_nothing()
    {
        using var scratch = new FfmpegScratch(_folder);

        var arguments = await scratch.FilterGraphAsync("[0:v]null[video]", TestContext.Current.CancellationToken);

        Assert.Equal(["-filter_complex", "[0:v]null[video]"], arguments);
        Assert.False(Directory.Exists(_folder));
    }

    /// <summary>
    /// Why: a Windows command line holds 32,767 characters, and a long film cut in many places has a
    /// graph longer than that. A long one is read from a file — and the file goes when the run does,
    /// whether ffmpeg worked or never started.
    /// </summary>
    [Fact]
    public async Task A_long_graph_and_the_chapters_are_read_from_files_deleted_afterwards()
    {
        var graph = new string('x', FfmpegScratch.InlineLimit + 1);
        IReadOnlyList<string> filters;
        IReadOnlyList<string> chapters;

        using (var scratch = new FfmpegScratch(_folder))
        {
            filters = await scratch.FilterGraphAsync(graph, TestContext.Current.CancellationToken);
            chapters = await scratch.ChaptersAsync([new FilmChapter("One", 0)], 1000, TestContext.Current.CancellationToken);

            Assert.Equal("-/filter_complex", filters[0]);
            Assert.Equal(graph, await File.ReadAllTextAsync(filters[1], TestContext.Current.CancellationToken));
            Assert.Equal(["-f", "ffmetadata", "-i"], chapters.Take(3));
            Assert.Contains("title=One", await File.ReadAllTextAsync(chapters[3], TestContext.Current.CancellationToken), StringComparison.Ordinal);
            Assert.All([filters[1], chapters[3]], file => Assert.StartsWith(_folder, file, StringComparison.Ordinal));
        }

        Assert.False(File.Exists(filters[1]));
        Assert.False(File.Exists(chapters[3]));
    }

    /// <summary>
    /// Why: the file a long graph is read from needs ffmpeg 7, and Debian and Ubuntu ship 6. The cutter
    /// moved a graph to a file past 8,000 characters while the vertical cut waited until 30,000; one limit
    /// for all keeps every graph that fits a Windows command line on it.
    /// </summary>
    [Fact]
    public async Task A_graph_up_to_the_limit_stays_on_the_command_line()
    {
        using var scratch = new FfmpegScratch(_folder);
        var graph = new string('x', FfmpegScratch.InlineLimit);

        var arguments = await scratch.FilterGraphAsync(graph, TestContext.Current.CancellationToken);

        Assert.Equal(["-filter_complex", graph], arguments);
    }

    /// <summary>Why: a graph that names files beside it keeps a drive letter's colon out, so it is named relative to where ffmpeg runs.</summary>
    [Fact]
    public async Task In_a_working_folder_the_graph_file_is_named_without_a_path()
    {
        string written;

        using (var scratch = FfmpegScratch.In(_folder))
        {
            var arguments = await scratch.FilterGraphAsync(new string('x', FfmpegScratch.InlineLimit + 1), TestContext.Current.CancellationToken);

            Assert.Equal(Path.GetFileName(arguments[1]), arguments[1]);
            written = Path.Combine(_folder, arguments[1]);
            Assert.True(File.Exists(written));
        }

        Assert.False(File.Exists(written));
    }
}

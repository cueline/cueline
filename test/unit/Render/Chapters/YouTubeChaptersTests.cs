using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The chapter list written beside every film for a YouTube description.
/// </summary>
public sealed class YouTubeChaptersTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-youtube-{Guid.NewGuid():N}");

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is not worth failing a test over.
        }
    }

    /// <summary>
    /// Why: chapter timestamps are ready to paste into a YouTube description —
    /// "00:00 Intro, 00:42 Installation…" — one line each, whole seconds rounded down as YouTube reads
    /// them, the first at 00:00.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_one_line_per_chapter_the_way_youtube_reads_them()
    {
        var text = YouTubeChapters.Text(
            [new FilmChapter("Intro", 0), new FilmChapter("Installation", 42_900), new FilmChapter("First film", 125_000)],
            200_000);

        Assert.Equal("00:00 Intro\n00:42 Installation\n02:05 First film\n", text);
    }

    /// <summary>
    /// Why: YouTube ignores a list that does not open at 00:00, and a film of an hour or more is
    /// timestamped with hours. A title broken over lines would start a line that is not a chapter.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Opens_at_zero_uses_hours_for_a_long_film_and_keeps_each_title_on_its_line()
    {
        var text = YouTubeChapters.Text(
            [new FilmChapter("Intro", 2500), new FilmChapter("Two\nlines", 3_725_000)],
            4_000_000);

        Assert.Equal("0:00:00 Intro\n1:02:05 Two lines\n", text);
    }

    /// <summary>
    /// Why: YouTube shows chapters only when there are at least three, each at least ten seconds
    /// long. The render report gives a warning when that is not so — not a failure.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Says_where_the_chapters_break_youtubes_rules()
    {
        Assert.Empty(YouTubeChapters.Problems(
            [new FilmChapter("A", 0), new FilmChapter("B", 10_000), new FilmChapter("C", 20_000)], 30_000));

        var problems = YouTubeChapters.Problems([new FilmChapter("A", 0), new FilmChapter("B", 25_000)], 31_000);

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("at least 3", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("\"B\" lasts 6 s", StringComparison.Ordinal));

        // Written as 00:10 and 00:20, which is ten seconds as YouTube reads it.
        Assert.Empty(YouTubeChapters.Problems(
            [new FilmChapter("A", 0), new FilmChapter("B", 10_900), new FilmChapter("C", 20_100)], 40_000));
    }

    /// <summary>
    /// Why: the file sits beside the film as &lt;slug&gt;-&lt;language&gt;.chapters.txt and is written even
    /// when YouTube would not take it — the warning goes to the report — while a film with no chapters
    /// gets no file at all.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_the_file_beside_the_film_and_warns_rather_than_fails()
    {
        var path = Path.Combine(folder, $"a-story-en{YouTubeChapters.Extension}");
        var none = Path.Combine(folder, $"b-story-en{YouTubeChapters.Extension}");
        using var warned = new StringWriter();

        Cut.WriteYouTubeChapters([new FilmChapter("Only", 0)], 5000, path, "en", warned);
        Cut.WriteYouTubeChapters([], 5000, none, "en", warned);

        Assert.Equal("00:00 Only\n", File.ReadAllText(path));
        Assert.False(File.Exists(none));
        Assert.Contains("WARNING: chapters en:", warned.ToString());
    }
}

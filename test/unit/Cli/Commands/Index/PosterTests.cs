using System.Globalization;
using System.Text.Json;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The cover of a finished film. The arguments are read as data, like the cutter's filter graph; the
/// last tests make a real film, because what matters is what the muxer does with those arguments,
/// and a film that lost its chapters still plays perfectly well.
/// </summary>
public sealed class PosterTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("cueline-poster-").FullName;

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Off until a project asks: a cover changes every film a project makes.</summary>
    [Fact]
    public void Is_off_when_the_project_says_nothing()
        => Assert.Null(new ProjectConfig().Look.Poster);

    [Fact]
    public void Is_read_from_the_look_of_the_project()
    {
        File.WriteAllText(Path.Combine(folder, ProjectConfig.FileName), """{ "look": { "poster": { "at": 3.5 } } }""");

        Assert.Equal(3.5, ProjectConfig.Load(folder).Look.Poster!.At);
    }

    /// <summary>
    /// Why: a player shows the file's cover, at whatever resolution it has so far, while the film
    /// loads, and a frame of the film shown that way looked pixelated. The file
    /// carries a black cover the size of the frame; the frame itself stays beside the film.
    /// </summary>
    [Fact]
    public void The_file_carries_a_black_cover_the_size_of_the_frame()
    {
        var arguments = string.Join(' ', Cover.BlackArguments("frame.png", "black.png"));

        Assert.Contains("-i frame.png -vf drawbox=t=fill:c=black -frames:v 1", arguments);
        Assert.EndsWith("-c:v png black.png", arguments);
    }

    /// <summary>
    /// Why: the poster sits beside the film under its name; a folder of published films holds several
    /// languages, and each needs its own picture.
    /// </summary>
    [Fact]
    public void Takes_the_name_of_a_film_that_has_one_of_its_own()
        => Assert.Equal(
            Path.Combine(folder, "a-story-en.poster.png"),
            Cover.PathFor(Path.Combine(folder, "a-story-en.mp4")));

    [Fact]
    public void Writes_the_moment_the_way_ffmpeg_reads_it_whatever_the_machine_thinks()
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pl-PL");

            Assert.Contains("2.5", Cover.FrameArguments("a-story-en.mp4", 2.5, "poster.png"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>A cover from an earlier run is a video stream too, and it must never be the source.</summary>
    [Fact]
    public void Takes_the_frame_from_the_picture_of_the_film()
        => Assert.Contains("0:V:0", Cover.FrameArguments("a-story-en.mp4", 1, "poster.png"));

    [Fact]
    public void Copies_everything_and_marks_the_second_picture_as_the_cover()
    {
        var arguments = string.Join(' ', Cover.EmbedArguments("a-story-en.mp4", "poster.png", "out.mp4"));

        Assert.Contains("-c copy", arguments);
        Assert.Contains("-disposition:v:1 attached_pic", arguments);
        Assert.Contains("-map_chapters 0", arguments);
        Assert.Contains("-map_metadata 0", arguments);
        Assert.Contains("-movflags +faststart", arguments);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10)]
    [InlineData(12.5)]
    public void Refuses_a_moment_the_film_does_not_have(double seconds)
        => Assert.Throws<RenderException>(() => Cover.Check(seconds, 10_000));

    [Fact]
    public void Accepts_the_opening_of_the_film()
        => Cover.Check(0, 10_000);

    [Fact]
    public void Takes_the_moment_that_was_typed_over_the_one_in_the_project()
    {
        File.WriteAllText(Path.Combine(folder, ProjectConfig.FileName), """{ "look": { "poster": { "at": 3 } } }""");

        Assert.Equal(1.5, Cli.Commands.Poster.Moment(Path.Combine(folder, "a-story-en.mp4"), "1.5"));
        Assert.Equal(3, Cli.Commands.Poster.Moment(Path.Combine(folder, "a-story-en.mp4"), null));
    }

    /// <summary>
    /// The index is made from manifests: a cover given to a finished film must reach its manifest, or the
    /// page shows the film without the thumbnail the command was run for.
    /// </summary>
    [Fact]
    public void Is_written_into_the_manifest_beside_the_film()
    {
        var film = Path.Combine(folder, "a-story-en.mp4");
        var manifest = Path.Combine(folder, FilmManifest.FileFor("a-story-en"));
        File.WriteAllText(manifest, """{ "cueline": "film/1", "slug": "a-story", "language": "en", "film": "a-story-en.mp4", "steps": [] }""");

        Assert.True(Cli.Commands.Poster.Record(film, Cover.PathFor(film)));
        Assert.Equal("a-story-en.poster.png", FilmManifest.TryRead(manifest)!.Poster);
        Assert.False(Cli.Commands.Poster.Record(film, Cover.PathFor(film)));
    }

    [Fact]
    public void Leaves_a_film_without_a_manifest_alone()
        => Assert.False(Cli.Commands.Poster.Record(Path.Combine(folder, "a-story-en.mp4"), Path.Combine(folder, "a-story-en.poster.png")));

    [Theory]
    [InlineData("2,5")]
    [InlineData("soon")]
    [InlineData("-1")]
    public void Refuses_what_is_not_a_moment(string at)
        => Assert.Throws<RenderException>(() => Cli.Commands.Poster.Moment(Path.Combine(folder, "a-story-en.mp4"), at));

    [Fact]
    public async Task Embeds_the_frame_and_keeps_the_chapters_and_the_length()
    {
        var film = await FilmAsync();
        var before = await StreamsAsync(film);

        var picture = await new Cover().MakeAsync(film, 1, TestContext.Current.CancellationToken);
        var after = await StreamsAsync(film);

        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, (await File.ReadAllBytesAsync(picture, TestContext.Current.CancellationToken))[..4]);
        Assert.Equal("png", CoverCodec(after));
        Assert.Equal(ChaptersOf(before), ChaptersOf(after));
        Assert.Equal(Length(before), Length(after));
        Assert.Equal(1, Covers(after));
        Assert.Equal(await HashAsync(Path.Combine(folder, "before.mp4"), "0:V:0"), await HashAsync(film, "0:V:0"));
        Assert.Equal(await HashAsync(Path.Combine(folder, "before.mp4"), "0:a:0"), await HashAsync(film, "0:a:0"));
        Assert.Equal([film, picture], Directory.GetFiles(folder).Where(f => !f.EndsWith("before.mp4", StringComparison.Ordinal)).Order());
    }

    /// <summary>A cover is a video stream too: a second run has to replace it, not add another.</summary>
    [Fact]
    public async Task Replaces_a_cover_it_made_before()
    {
        var film = await FilmAsync();

        await new Cover().MakeAsync(film, 1, TestContext.Current.CancellationToken);
        await new Cover().MakeAsync(film, 2, TestContext.Current.CancellationToken);

        Assert.Equal(1, Covers(await StreamsAsync(film)));
    }

    /// <summary>Asked for a frame that is not there, it leaves the film alone.</summary>
    [Fact]
    public async Task Leaves_the_film_as_it_was_when_there_is_no_such_frame()
    {
        var film = await FilmAsync();
        var bytes = await File.ReadAllBytesAsync(film, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<RenderException>(() => new Cover().MakeAsync(film, 60, TestContext.Current.CancellationToken));

        Assert.Equal(bytes, await File.ReadAllBytesAsync(film, TestContext.Current.CancellationToken));
        Assert.Equal([film], Directory.GetFiles(folder).Where(f => !f.EndsWith("before.mp4", StringComparison.Ordinal)));
    }

    // A three-second film with sound and two chapters, kept once more as it was.
    private async Task<string> FilmAsync()
    {
        await RequireAsync("ffmpeg");
        await RequireAsync("ffprobe");

        var film = Path.Combine(folder, "a-story-en.mp4");
        var chapters = Path.Combine(folder, "chapters.txt");

        await File.WriteAllTextAsync(
            chapters,
            Chapters.Metadata([new FilmChapter("One", 0), new FilmChapter("Two", 1500)], 3000),
            TestContext.Current.CancellationToken);

        await ExternalTool.RunAsync(
            "ffmpeg",
            [
                "-v", "error", "-y",
                "-f", "lavfi", "-i", "testsrc=size=320x240:rate=10:duration=3",
                "-f", "lavfi", "-i", "sine=duration=3",
                "-f", "ffmetadata", "-i", chapters,
                "-map", "0:v", "-map", "1:a", "-map_chapters", "2",
                "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac",
                film,
            ],
            input: null,
            TestContext.Current.CancellationToken);

        File.Delete(chapters);
        File.Copy(film, Path.Combine(folder, "before.mp4"));

        return film;
    }

    private static async Task RequireAsync(string tool)
    {
        try
        {
            await ExternalTool.ProbeAsync(tool);
        }
        catch (RenderException)
        {
            Assert.Skip($"{tool} is not on this machine.");
        }
    }

    private static async Task<JsonElement> StreamsAsync(string film)
        => JsonDocument.Parse(await ExternalTool.RunAsync(
            "ffprobe",
            ["-v", "error", "-show_streams", "-show_chapters", "-show_format", "-of", "json", film],
            input: null,
            TestContext.Current.CancellationToken)).RootElement;

    private static string[] ChaptersOf(JsonElement probe)
        => probe.GetProperty("chapters").EnumerateArray()
            .Select(c => $"{c.GetProperty("start_time").GetString()} {c.GetProperty("tags").GetProperty("title").GetString()}")
            .ToArray();

    private static string Length(JsonElement probe)
        => probe.GetProperty("format").GetProperty("duration").GetString()!;

    private static int Covers(JsonElement probe)
        => probe.GetProperty("streams").EnumerateArray()
            .Count(s => s.GetProperty("disposition").GetProperty("attached_pic").GetInt32() == 1);

    private static string CoverCodec(JsonElement probe)
        => probe.GetProperty("streams").EnumerateArray()
            .Single(s => s.GetProperty("disposition").GetProperty("attached_pic").GetInt32() == 1)
            .GetProperty("codec_name").GetString()!;

    private static Task<string> HashAsync(string film, string stream)
        => ExternalTool.RunAsync(
            "ffmpeg",
            ["-v", "error", "-i", film, "-map", stream, "-c", "copy", "-f", "md5", "-"],
            input: null,
            TestContext.Current.CancellationToken);
}

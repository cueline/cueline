using System.Globalization;

using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The vertical and square versions made by the real ffmpeg from tiny films it draws itself (lavfi):
/// what size comes out, whether the window really follows a known path, whether the subtitles are
/// really in the picture, and whether a slate is fitted whole. What ffmpeg accepts and what it draws is
/// something no reading of the graph as a string can prove. Skipped, not failed, where ffmpeg is not
/// installed.
/// </summary>
public sealed class SocialFormatsOnFilmTests : IDisposable
{
    private const int Width = 640;
    private const int Height = 360;
    private const int Fps = 30;

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-social-{Guid.NewGuid():N}");

    public SocialFormatsOnFilmTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is not worth failing a test over.
        }
    }

    /// <summary>
    /// Why: the platforms take 1080×1920 and 1080×1080 and nothing else fills their frame, and the
    /// version keeps the film's sound and length — it is the same film, reframed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Makes_both_versions_at_their_platform_size_with_the_films_sound()
    {
        await FilmStructureOnFilmTests.RequireFfmpegAsync();

        var film = await FilmAsync("film.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=2", withSound: true);
        var plan = new FilmPlan([new FilmSegment(1, 0, 2000)], [], [], 2000);

        foreach (var format in SocialFormat.All)
        {
            var version = await new SocialCut(Options()).MakeAsync(
                plan, film, format, Path.Combine(folder, format.FileFor("story-en")), TestContext.Current.CancellationToken);

            Assert.Equal($"{format.Width},{format.Height}", await SizeAsync(version));
            Assert.InRange(await new FilmProbe().MeasureAsync(version, TestContext.Current.CancellationToken), 1900, 2100);
            Assert.True(await new FilmProbe().HasAudioAsync(version, TestContext.Current.CancellationToken), $"The {format.Name} version lost the sound.");
        }
    }

    /// <summary>
    /// Why: the whole point of the vertical version is a window that follows the action. On a real
    /// film with a white square that jumps from the left to the right of the picture, and the step
    /// targets saying so, the square must be in the middle of the vertical version both before and
    /// after the jump — found in the decoded frames, not read off the commands.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_window_follows_the_targets_on_a_real_film()
    {
        await FilmStructureOnFilmTests.RequireFfmpegAsync();

        // A white square at 150..190 for two seconds, then at 450..490; the rows 160..200 both times.
        var film = await FilmAsync(
            "jump.mp4",
            $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=4," +
            "drawbox=x=150:y=160:w=40:h=40:color=white:t=fill:enable='lt(t,2)'," +
            "drawbox=x=450:y=160:w=40:h=40:color=white:t=fill:enable='gte(t,2)'");

        var aspect = Width / (double)Height;
        var plan = new FilmPlan([new FilmSegment(1, 0, 4000)], [], [], 4000)
        {
            Targets =
            [
                new CameraTarget(1, 0, 500, [new ControlBox(150.0 / Width, 160.0 / Height, 40.0 / Width, 40.0 / Height)], aspect),
                new CameraTarget(2, 2000, 2500, [new ControlBox(450.0 / Width, 160.0 / Height, 40.0 / Width, 40.0 / Height)], aspect),
            ],
        };

        var version = await new SocialCut(Options()).MakeAsync(
            plan, film, SocialFormat.Vertical, Path.Combine(folder, "jump.vertical.mp4"), TestContext.Current.CancellationToken);

        // The square's row in the version: 180 of 360, scaled to 1920.
        var before = await BrightCentreAsync(version, 1000, 960);
        var after = await BrightCentreAsync(version, 3700, 960);

        Assert.True(before is > 440 and < 640, $"Before the jump the square is at x={before} of 1080, not in the middle.");
        Assert.True(after is > 440 and < 640, $"After the jump the square is at x={after} of 1080, not in the middle.");
    }

    /// <summary>
    /// Why: a feed plays without sound, so the subtitles must really be in the picture of the version —
    /// in its lower part, above the platform's controls — while the sentence is said, and gone after.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Burns_the_subtitles_into_the_lower_part_of_the_picture()
    {
        await FilmStructureOnFilmTests.RequireFfmpegAsync();

        if (!await SocialCut.CanBurnSubtitlesAsync(cancellationToken: TestContext.Current.CancellationToken))
            Assert.Skip("This ffmpeg has no libass, so it cannot burn subtitles.");

        var film = await FilmAsync("quiet.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=3");
        var plan = new FilmPlan([new FilmSegment(1, 0, 3000)], [new PlacedClip(1, "a.wav", 200, 1300, "Click Save to keep your changes.")], [], 3000);

        var version = await new SocialCut(Options()).MakeAsync(
            plan, film, SocialFormat.Vertical, Path.Combine(folder, "quiet.vertical.mp4"), TestContext.Current.CancellationToken);

        // The subtitle's box ends 422 px above the bottom; its line or two sit just above that.
        var said = await BrightShareAsync(version, 900, 1300, 1500);
        var after = await BrightShareAsync(version, 2500, 1300, 1500);
        var top = await BrightShareAsync(version, 900, 200, 400);

        Assert.True(said > 0.02, $"Only {said:P1} of the lower band is light while the sentence is said: no subtitle.");
        Assert.True(after < 0.001, $"{after:P1} of the lower band is still light after the sentence.");
        Assert.True(top < 0.001, $"{top:P1} of the top of the picture is light: the subtitle is not at the bottom.");

        var srt = Subtitles.ToSrt(plan);
        Assert.Equal("1\n00:00:00,200 --> 00:00:01,500\nClick Save to keep your changes.\n", srt);
    }

    /// <summary>
    /// Why: a title card cut to a third of its width loses its words. During the card the version
    /// shows it whole — its far-left edge included — over a blurred copy of itself, and the recording
    /// after it is seen through the camera's window again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Fits_the_title_card_whole_and_follows_the_recording_after_it()
    {
        await FilmStructureOnFilmTests.RequireFfmpegAsync();

        // One second of card: blue, with a green band down its first tenth. Then the recording: grey.
        var film = await FilmAsync(
            "carded.mp4",
            $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=3," +
            $"drawbox=x=0:y=0:w={Width}:h={Height}:color=0x4070c0:t=fill:enable='lt(t,1)'," +
            $"drawbox=x=0:y=0:w=64:h={Height}:color=0x00c000:t=fill:enable='lt(t,1)'," +
            $"drawbox=x=0:y=0:w={Width}:h={Height}:color=0x808080:t=fill:enable='gte(t,1)'");

        var plan = new FilmPlan([new FilmSegment(1, 0, 2000)], [], [], 3000);

        var version = await new SocialCut(Options() with { Bumper = new BumperOptions("card.png", 1000) }).MakeAsync(
            plan, film, SocialFormat.Vertical, Path.Combine(folder, "carded.vertical.mp4"), TestContext.Current.CancellationToken);

        // Fitted, the card is 1080 wide and 608 tall in the middle of 1920: its green band is the first 108 columns.
        var (r, g, b) = await PixelAsync(version, 500, 40, 960);
        Assert.True(g > 150 && r < 80 && b < 80, $"The card's left edge should be in the picture, fitted whole; got {r},{g},{b}.");

        // Above the fitted card is its blurred, darkened copy — blue — not black bars.
        var (br, bg, bb) = await PixelAsync(version, 500, 540, 300);
        Assert.True(bb > 90 && bb > br + 30, $"Above the card should be a blurred copy of it, not black; got {br},{bg},{bb}.");

        // After the card, the window again: the whole picture grey, edge to edge.
        var (gr, gg, gb) = await PixelAsync(version, 2000, 40, 960);
        Assert.True(Math.Abs(gr - 128) < 20 && Math.Abs(gg - 128) < 20 && Math.Abs(gb - 128) < 20, $"After the card the recording should fill the picture; got {gr},{gg},{gb}.");
    }

    private static CutOptions Options() => new()
    {
        Width = Width,
        Height = Height,
        Fps = Fps,
        Preset = "ultrafast",
    };

    private async Task<string> FilmAsync(string name, string source, bool withSound = false)
    {
        var path = Path.Combine(folder, name);
        var seconds = source.Split(":d=")[1].Split([',', ':'])[0];

        await ExternalTool.RunAsync(
            "ffmpeg",
            withSound
                ? ["-v", "error", "-y", "-f", "lavfi", "-i", source, "-f", "lavfi", "-i", $"sine=frequency=440:sample_rate=48000:duration={seconds}",
                   "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest", path]
                : ["-v", "error", "-y", "-f", "lavfi", "-i", source, "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", path],
            input: null,
            TestContext.Current.CancellationToken);

        return path;
    }

    private static async Task<string> SizeAsync(string film)
        => (await ExternalTool.RunAsync(
            "ffprobe",
            ["-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height", "-of", "csv=p=0", film],
            input: null,
            TestContext.Current.CancellationToken)).Trim();

    /// <summary>One frame, as grey levels, rows <paramref name="top"/> to <paramref name="bottom"/> of it.</summary>
    private static async Task<byte[]> RowsAsync(string film, int atMs, int top, int bottom)
        => await ExternalTool.RunBytesAsync(
            "ffmpeg",
            [
                "-v", "error",
                "-ss", Seconds(atMs),
                "-i", film,
                "-frames:v", "1",
                "-vf", $"format=gray,crop=iw:{bottom - top}:0:{top}",
                "-f", "rawvideo", "-pix_fmt", "gray", "-",
            ],
            TestContext.Current.CancellationToken);

    /// <summary>Where along one row of a frame the light pixels are, on average.</summary>
    private static async Task<double> BrightCentreAsync(string film, int atMs, int row)
    {
        var pixels = await RowsAsync(film, atMs, row, row + 1);
        var bright = Enumerable.Range(0, pixels.Length).Where(x => pixels[x] > 200).ToList();

        return bright.Count == 0 ? -1 : bright.Average();
    }

    /// <summary>How much of a band of a frame is light.</summary>
    private static async Task<double> BrightShareAsync(string film, int atMs, int top, int bottom)
    {
        var pixels = await RowsAsync(film, atMs, top, bottom);

        return pixels.Count(p => p > 200) / (double)pixels.Length;
    }

    private static Task<(int R, int G, int B)> PixelAsync(string film, int atMs, int x, int y)
        => FfmpegFilm.PixelAsync(film, atMs, x, y);

    private static string Seconds(int ms) => (ms / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
}

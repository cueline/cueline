using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Insets and clips on real encoded video. Everything is drawn by ffmpeg itself (lavfi) and cut by
/// the real cutter, then single frames are pulled out and their pixels read — so what is tested is
/// the graph ffmpeg actually accepts and what it actually draws, which no reading of the graph as
/// a string can prove. Skipped, not failed, where ffmpeg is not installed.
/// </summary>
public sealed class InsetsOnFilmTests : IDisposable
{
    private const int Width = 640;
    private const int Height = 360;
    private const int Fps = 30;

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-insets-{Guid.NewGuid():N}");

    public InsetsOnFilmTests() => Directory.CreateDirectory(folder);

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
    /// Why: the inset is the frame mechanism. On a real film it must be there,
    /// in the top-right corner, for exactly its step — not before, not after — with its highlight box
    /// drawn where the element was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Lays_the_inset_on_the_film_for_its_step_only_with_its_highlight()
    {
        await RequireFfmpegAsync();

        var take = await DrawAsync("take.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=4");
        var picture = await DrawAsync("inset.png", "color=c=0x00c000:s=200x100:d=1", still: true);

        var layer = new InsetLayer(1, 1000, 2000, picture, false, "top-right", 0.25,
            Highlight: new PixelRect(50, 25, 100, 50), PictureWidth: 200, PictureHeight: 100);

        var film = await new Cutter(Options() with { Insets = [layer] })
            .CutAsync(new FilmPlan([new FilmSegment(1, 0, 4000)], [], [], 4000), new Dictionary<int, string> { [1] = take }, folder, Path.Combine(folder, "film.mp4"), TestContext.Current.CancellationToken);

        // A quarter of 640 is 160, less a 5-pixel frame a side: the picture is 150 × 74, its frame's
        // outer edge 32 pixels from the top and the right. So the picture spans x 453–603, y 37–111,
        // and the element (50,25 100×50 in the picture, at three quarters) x 490–565, y 56–93.
        var (inside, x, y) = (await PixelAsync(film, 2000, 528, 74), 528, 74);
        var line = await PixelAsync(film, 2000, 488, 74);
        var round = await PixelAsync(film, 2000, 462, 74);

        Assert.True(IsGreen(inside), $"At 2 s the inset should be at ({x},{y}); found {inside}.");
        Assert.True(IsBackground(await PixelAsync(film, 500, 528, 74)), "Before its step the inset must not be there.");
        Assert.True(IsBackground(await PixelAsync(film, 3600, 528, 74)), "After its step the inset must be gone.");
        Assert.True(line.R > 170 && line.G < 140, $"The highlight box should be drawn round the element; found {line}.");
        Assert.True(round.G is > 90 and < 160 && round.R < 60, $"Round the element the picture should be darkened; found {round}.");
        Assert.True(IsBackground(await PixelAsync(film, 2000, 610, 74)), "The frame must keep its margin from the right edge.");
    }

    /// <summary>
    /// Why: a clip is played full-frame where its step stands, and a clip shorter than its step holds
    /// its last frame instead of going black; the recording resumes after it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Splices_a_clip_into_the_film_and_holds_its_last_frame()
    {
        await RequireFfmpegAsync();

        var take = await DrawAsync("take.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=2");
        var clip = await DrawAsync("clip.mp4", "color=c=0x0000ff:s=320x240:r=25:d=0.5");

        var plan = new FilmPlan(
            [new FilmSegment(1, 0, 1000), new FilmSegment(1, 0, 1500, Clip: "clip.mp4", ClipStep: 2), new FilmSegment(1, 1000, 2000)],
            [],
            [],
            3500);

        var film = await new Cutter(Options() with { ClipFiles = new Dictionary<int, string> { [2] = clip } })
            .CutAsync(plan, new Dictionary<int, string> { [1] = take }, folder, Path.Combine(folder, "film.mp4"), TestContext.Current.CancellationToken);

        Assert.True(IsBackground(await PixelAsync(film, 500, 320, 180)));
        Assert.True(IsBlue(await PixelAsync(film, 1200, 320, 180)), "The clip should be playing.");
        Assert.True(IsBlue(await PixelAsync(film, 2300, 320, 180)), "A short clip should hold its last frame.");
        Assert.True(IsBackground(await PixelAsync(film, 3000, 320, 180)), "The recording should resume after the clip.");
        Assert.InRange(await DurationMsAsync(film), 3400, 3600);
    }

    /// <summary>
    /// Why: guide.html is written beside guide.md from the finished film, and a project that turns it
    /// off in cueline.json must not keep a stale one from an earlier cut.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Writes_guide_html_beside_guide_md_and_removes_it_when_turned_off()
    {
        await RequireFfmpegAsync();

        var film = await DrawAsync("film.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=2");
        var plan = new FilmPlan([new FilmSegment(1, 0, 2000)], [], [new StepFrame(1, 1000, new ControlBox(0.1, 0.1, 0.2, 0.2))], 2000);
        var steps = new StepsDocument("1", "s", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "S" },
            [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, ["Click it."]) })]);
        var into = Path.Combine(folder, "out");

        await new Guide().WriteAsync(plan, steps, film, "en", into, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(File.Exists(Path.Combine(into, Guide.FileName)));
        Assert.True(File.Exists(Path.Combine(into, Guide.HtmlFileName)));
        Assert.True(File.Exists(Path.Combine(into, "frames", "step-01-control.png")));

        await new Guide().WriteAsync(plan, steps, film, "en", into, html: false, TestContext.Current.CancellationToken);

        Assert.True(File.Exists(Path.Combine(into, Guide.FileName)));
        Assert.False(File.Exists(Path.Combine(into, Guide.HtmlFileName)));
    }

    private static CutOptions Options() => new()
    {
        Width = Width,
        Height = Height,
        Fps = Fps,
        Preset = "ultrafast",
        InsetLook = new InsetLook { FadeMs = 100 },
    };

    private static bool IsGreen((int R, int G, int B) p) => p.G > 150 && p.R < 90 && p.B < 90;

    private static bool IsBlue((int R, int G, int B) p) => p.B > 180 && p.R < 80 && p.G < 80;

    private static bool IsBackground((int R, int G, int B) p) => p.R < 60 && p.G < 60 && p.B < 70;

    private Task<string> DrawAsync(string name, string source, bool still = false)
        => FfmpegFilm.DrawAsync(folder, name, source, still);

    /// <summary>One pixel of one frame, as ffmpeg decodes it.</summary>
    private static Task<(int R, int G, int B)> PixelAsync(string film, int atMs, int x, int y)
        => FfmpegFilm.PixelAsync(film, atMs, x, y);

    private static Task<int> DurationMsAsync(string film) => FfmpegFilm.DurationMsAsync(film);

    private static Task RequireFfmpegAsync() => FfmpegFilm.RequireAsync();
}

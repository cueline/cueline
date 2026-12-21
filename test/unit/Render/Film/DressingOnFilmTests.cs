using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The project's own videos before and after the film, on real encoded video drawn by ffmpeg itself
/// (lavfi) and cut by the real <see cref="Cutter"/>. Whether a video of another size, rate and sound
/// is accepted by concat — and plays where the plan says — is something no reading of the graph can
/// prove. Skipped, not failed, where ffmpeg is not installed.
/// </summary>
public sealed class DressingOnFilmTests : IDisposable
{
    private const int Width = 640;
    private const int Height = 360;
    private const int Fps = 30;

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-dressing-{Guid.NewGuid():N}");

    public DressingOnFilmTests() => Directory.CreateDirectory(folder);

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
    /// Why: a queue's --timeout and STOP reach the cut too: a cancelled cut stops measuring its videos
    /// instead of waiting for ffprobe.
    /// </summary>
    [Fact]
    public async Task A_cancelled_cut_stops_measuring_its_opening_video()
    {
        await FilmStructureOnFilmTests.RequireFfmpegAsync();

        var video = Path.Combine(folder, "intro.mp4");
        File.WriteAllText(video, "not a film yet");

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Cut.DressingVideoAsync(video, "opening", Cueline.Artifacts.ProjectPaths.Defaults(folder), cancelled.Token));
    }

    /// <summary>
    /// Why: on a real film the five parts must follow one another in their order — opening video, card,
    /// recording, end slate, closing video — each where the plan puts it, the film exactly as long as the
    /// plan, the opening video's sound with its picture, the closing video (another size, another rate,
    /// no sound at all) re-encoded to the film's and played over silence, and the trail written into the
    /// film counting the closing video as well as the slate.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Plays_opening_video_card_film_slate_and_closing_video_in_order()
    {
        await FilmStructureOnFilmTests.RequireFfmpegAsync();

        var take = await DrawAsync("take.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=2");
        var card = await DrawAsync("card.png", $"color=c=0xff0000:s={Width}x{Height}:d=1", still: true);
        var slate = await DrawAsync("slate.png", $"color=c=0xffffff:s={Width}x{Height}:d=1", still: true);

        // An ident with a tone, at the film's size; a sign-off of another shape and rate, with no sound.
        var opening = Path.Combine(folder, "intro.mp4");
        await ExternalTool.RunAsync(
            "ffmpeg",
            ["-v", "error", "-y", "-f", "lavfi", "-i", $"color=c=0x00c000:s={Width}x{Height}:r={Fps}:d=1",
             "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=44100:duration=1",
             "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest", opening],
            input: null,
            TestContext.Current.CancellationToken);
        var closing = await DrawAsync("end.mp4", "color=c=0x0000ff:s=320x240:r=25:d=1");

        var openingVideo = await Cut.DressingVideoAsync(opening, "opening", Cueline.Artifacts.ProjectPaths.Defaults(folder));
        var closingVideo = await Cut.DressingVideoAsync(closing, "closing", Cueline.Artifacts.ProjectPaths.Defaults(folder));

        Assert.True(openingVideo!.HasAudio);
        Assert.False(closingVideo!.HasAudio);
        Assert.InRange(openingVideo.Ms, 950, 1100);

        // The lengths as a real cut would take them: measured, not assumed.
        var (leadIn, trail) = Cut.AroundMs(openingVideo, new BumperOptions(card, 1000), new BumperOptions(slate, 1000), closingVideo);
        var plan = new FilmPlan([new FilmSegment(1, 0, 2000)], [], [], leadIn + 2000 + trail, TrailMs: trail);

        var film = await new Cutter(Options() with
        {
            OpeningVideo = openingVideo,
            Bumper = new BumperOptions(card, 1000),
            Outro = new BumperOptions(slate, 1000),
            ClosingVideo = closingVideo,
        }).CutAsync(plan, new Dictionary<int, string> { [1] = take }, folder, Path.Combine(folder, "film.mp4"), TestContext.Current.CancellationToken);

        var o = openingVideo.Ms;

        Assert.True(IsGreen(await PixelAsync(film, o / 2, 320, 180)), "The opening video should come first.");
        Assert.True(IsRed(await PixelAsync(film, o + 500, 320, 180)), "The card should follow the opening video.");
        Assert.True(IsBackground(await PixelAsync(film, o + 2000, 320, 180)), "The recording should follow the card.");
        Assert.True(IsWhite(await PixelAsync(film, o + 3500, 320, 180)), "The end slate should follow the recording.");
        Assert.True(IsBlue(await PixelAsync(film, plan.DurationMs - 400, 320, 180)), "The closing video should end the film.");

        // Fitted, not stretched: a 4:3 sign-off in a 16:9 film is padded at its sides.
        Assert.False(IsBlue(await PixelAsync(film, plan.DurationMs - 400, 5, 180)), "The closing video should be fitted, not stretched.");

        Assert.InRange(await new FilmProbe().MeasureAsync(film, TestContext.Current.CancellationToken), plan.DurationMs - 100, plan.DurationMs + 100);
        Assert.Equal(trail, await new FilmProbe().TrailMsAsync(film, TestContext.Current.CancellationToken));

        Assert.True(await new FilmProbe().HasAudioAsync(film, TestContext.Current.CancellationToken));
        Assert.True(await LoudnessAsync(film, 200, o - 200) > 0.03, "The opening video keeps its sound.");
        Assert.True(await LoudnessAsync(film, o + 1200, o + 2800) < 0.005, "The recording has no sound of its own here.");
        Assert.True(await LoudnessAsync(film, plan.DurationMs - 800, plan.DurationMs - 200) < 0.005, "A video without sound plays over silence.");
    }

    private static CutOptions Options() => new()
    {
        Width = Width,
        Height = Height,
        Fps = Fps,
        Preset = "ultrafast",
    };

    private static bool IsRed((int R, int G, int B) p) => p.R > 180 && p.G < 80 && p.B < 80;

    private static bool IsGreen((int R, int G, int B) p) => p.G > 150 && p.R < 80 && p.B < 80;

    private static bool IsBlue((int R, int G, int B) p) => p.B > 180 && p.R < 80 && p.G < 80;

    private static bool IsWhite((int R, int G, int B) p) => p.R > 200 && p.G > 200 && p.B > 200;

    private static bool IsBackground((int R, int G, int B) p) => p.R is > 22 and < 50 && p.G is > 30 and < 56 && p.B is > 36 and < 64;

    private Task<string> DrawAsync(string name, string source, bool still = false)
        => FfmpegFilm.DrawAsync(folder, name, source, still);

    /// <summary>One pixel of one frame, as ffmpeg decodes it.</summary>
    private static Task<(int R, int G, int B)> PixelAsync(string film, int atMs, int x, int y)
        => FfmpegFilm.PixelAsync(film, atMs, x, y);

    /// <summary>The root mean square of the film's sound between two moments, from 0 to 1.</summary>
    private static Task<double> LoudnessAsync(string film, int fromMs, int toMs)
        => FfmpegFilm.LoudnessAsync(film, fromMs, toMs);
}

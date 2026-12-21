using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Music under the narration: when it ducks, how loud it is at every moment, and how it reaches the
/// filter graph.
/// </summary>
public sealed class MusicTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-music-{Guid.NewGuid():N}");

    public MusicTests() => Directory.CreateDirectory(folder);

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
    /// Why: music ducks when the narrator speaks and comes back in pauses.
    /// The stretches come from the plan's sentences; a breath between paragraphs is too short for the
    /// music to come back in, so it stays down rather than pumping.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Ducks_under_every_sentence_and_stays_down_through_a_breath()
    {
        var ducks = Music.Ducks(
            [
                new PlacedClip(1, "1.wav", 1000, 2000, "One."),
                new PlacedClip(1, "2.wav", 3400, 1000, "Two."),   // 400 ms after: a breath
                new PlacedClip(2, "3.wav", 8000, 1500, "Three."),  // 3.6 s after: a pause
            ],
            fadeMs: 400);

        Assert.Equal([(1000, 4400), (8000, 9500)], ducks);
    }

    /// <summary>
    /// Why: deterministic ducking means the loudness is written down as a function of time before
    /// ffmpeg starts: the track's level, less a trapezium for every stretch — down over the fade before
    /// the first word, back over the fade after the last.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_the_loudness_as_a_function_of_time()
    {
        Assert.Equal(
            "0.25-0.19*(clip((t-0.6)/0.4,0,1)*clip((4.8-t)/0.4,0,1)+clip((t-7.6)/0.4,0,1)*clip((9.9-t)/0.4,0,1))",
            Music.Volume([(1000, 4400), (8000, 9500)], 0.25, 0.06, 400));

        Assert.Equal("0.25-0.19*(clip((t-(-0.3))/0.4,0,1)*clip((2.4-t)/0.4,0,1))", Music.Volume([(100, 2000)], 0.25, 0.06, 400));
        Assert.Equal("0.5-0.5*(between(t,1,2))", Music.Volume([(1000, 2000)], 0.5, 0, 0));
        Assert.Equal("0.25", Music.Volume([], 0.25, 0.06, 400));
    }

    /// <summary>
    /// Why: the music is opened last of all inputs, so a film without it is handed to ffmpeg exactly as
    /// before; it is mixed under the narration at the level worked out above, and a film with music and
    /// nothing said still gets a sound track.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Mixes_the_music_under_the_narration_from_the_last_input()
    {
        var plan = new FilmPlan([new FilmSegment(1, 0, 10_000)], [new PlacedClip(1, "1.wav", 1000, 2000, "One.")], [], 10_000);
        var silent = plan with { Clips = [] };
        var inputs = new Dictionary<int, int> { [1] = 0 };
        var music = new MusicOptions("theme.mp3", 0.25, 0.06, 400);

        var without = new Cutter().Filters(plan, inputs);
        var with = new Cutter(new CutOptions { Music = music }).Filters(plan, inputs);
        var chaptered = new Cutter(new CutOptions { Music = music, Chapters = [new FilmChapter("A", 0)] }).Filters(plan, inputs);
        var alone = new Cutter(new CutOptions { Music = music }).Filters(silent, inputs);

        Assert.EndsWith("amix=inputs=1:duration=longest:normalize=0,apad[audio]", without);
        Assert.Contains("[2:a]aresample=48000,aformat=channel_layouts=mono,atrim=duration=10,", with);
        Assert.Contains("volume=eval=frame:volume='0.25-0.19*(", with);
        Assert.Contains("afade=t=out:st=8:d=2[music]", with);
        Assert.EndsWith("apad[voice];[voice][music]amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.944:attack=5:release=50:level=0:latency=1[audio]", with);
        Assert.DoesNotContain("alimiter", without);
        Assert.Contains("[3:a]aresample", chaptered);
        Assert.Contains("[1:a]aresample", alone);
        Assert.EndsWith("[music]apad[audio]", alone);
    }

    /// <summary>
    /// Why: a setting that cannot mean anything stops the cut before a long encode, with the setting
    /// named — no file, music louder under the narration than between sentences, or a track not there.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_music_settings_that_cannot_mean_anything()
    {
        var paths = ProjectPaths.For(folder, new ProjectConfig());
        Directory.CreateDirectory(paths.Assets);
        File.WriteAllBytes(Path.Combine(paths.Assets, "theme.mp3"), [0]);

        Assert.Null(Cut.MusicFrom(null, paths));
        Assert.Equal(Path.Combine(paths.Assets, "theme.mp3"), Cut.MusicFrom(new MusicEntry { File = "theme.mp3" }, paths)!.File);
        Assert.Throws<RenderException>(() => Cut.MusicFrom(new MusicEntry(), paths));
        Assert.Throws<RenderException>(() => Cut.MusicFrom(new MusicEntry { File = "theme.mp3", Volume = 0.1, DuckTo = 0.2 }, paths));
        Assert.Throws<RenderException>(() => Cut.MusicFrom(new MusicEntry { File = "theme.mp3", Volume = 1.5 }, paths));
        Assert.Throws<RenderException>(() => Cut.MusicFrom(new MusicEntry { File = "theme.mp3", FadeMs = -1 }, paths));
        Assert.Throws<RenderException>(() => Cut.MusicFrom(new MusicEntry { File = "missing.mp3" }, paths));
    }
}

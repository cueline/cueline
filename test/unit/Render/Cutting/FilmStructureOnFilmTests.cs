using Cueline.Cli;
using Cueline.Render;

using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary>
/// The agenda, the end slate and the music on real encoded video, drawn by ffmpeg itself (lavfi) and
/// cut by the real <see cref="Cutter"/>. What ffmpeg accepts and what it actually draws or plays is
/// something no reading of the graph as a string can prove. Skipped, not failed, where ffmpeg — or,
/// for the agenda, Chromium — is not installed.
/// </summary>
public sealed class FilmStructureOnFilmTests : IDisposable
{
    private const int Width = 640;
    private const int Height = 360;
    private const int Fps = 30;

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-structure-{Guid.NewGuid():N}");

    public FilmStructureOnFilmTests() => Directory.CreateDirectory(folder);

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
    /// Why: the agenda is drawn after planning and spliced in as a clip, and the end slate is joined
    /// after the film. On a real film the agenda must play where its step stands, the recording resume
    /// after it, and the end slate fill the last seconds — with the film exactly as long as the plan.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Plays_the_agenda_where_its_step_stands_and_ends_on_the_end_slate()
    {
        await RequireFfmpegAsync();

        var take = await DrawAsync("take.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=2");
        var outro = await DrawAsync("outro.png", $"color=c=0xff0000:s={Width}x{Height}:d=1", still: true);

        string agenda;

        try
        {
            agenda = await Dressing.AgendaAsync(
                page: null, "What we will see", [new AgendaItem("Installing", 1000), new AgendaItem("Using", 1000)],
                "Film", "en", "step-02", folder, Width, Height, 1500, Fps, folder);
        }
        catch (PlaywrightException ex) when (ex.Message.Contains("Executable doesn't exist", StringComparison.Ordinal))
        {
            Assert.Skip("Chromium is not installed for Playwright on this machine.");
            return;
        }

        var plan = new FilmPlan(
            [new FilmSegment(1, 0, 1000), new FilmSegment(1, 0, 1500, Clip: FilmPlan.AgendaClip, ClipStep: 2), new FilmSegment(1, 1000, 2000)],
            [],
            [],
            5000,
            TrailMs: 1500);

        var film = await new Cutter(Options() with
        {
            ClipFiles = new Dictionary<int, string> { [2] = agenda },
            Outro = new BumperOptions(outro, 1500),
        }).CutAsync(plan, new Dictionary<int, string> { [1] = take }, folder, Path.Combine(folder, "film.mp4"), TestContext.Current.CancellationToken);

        // The shipped slate is the title card's dark grey with light type; at its edge it is the background.
        Assert.True(IsBackground(await PixelAsync(film, 500, 320, 180)), "The recording should come first.");
        Assert.True(IsSlate(await PixelAsync(film, 1700, 5, 5)), "The agenda should be playing.");
        Assert.True(IsBackground(await PixelAsync(film, 2900, 320, 180)), "The recording should resume after the agenda.");
        Assert.True(IsRed(await PixelAsync(film, 3700, 320, 180)), "The end slate should begin where the plan ends.");
        Assert.True(IsRed(await PixelAsync(film, 4850, 320, 180)), "The film should end on the whole end slate.");
        Assert.InRange(await DurationMsAsync(film), 4900, 5100);
        Assert.Equal(1500, await new FilmProbe().TrailMsAsync(film, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Why: on a real film the music has to be at its level between sentences, down under a sentence,
    /// and back once the sentence is over — heard, not read off the graph. The sentence here is silence,
    /// so what is measured is the music alone.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Plays_the_music_down_under_a_sentence_and_back_after_it()
    {
        await RequireFfmpegAsync();

        var take = await DrawAsync("take.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=6");
        var music = await DrawAsync("theme.wav", "sine=frequency=440:sample_rate=48000:duration=4", audio: true);
        await DrawAsync("voice.wav", "anullsrc=r=48000:cl=mono:d=1", audio: true);

        var plan = new FilmPlan([new FilmSegment(1, 0, 6000)], [new PlacedClip(1, "voice.wav", 1500, 1000, "…")], [], 6000);

        var film = await new Cutter(Options() with { Music = new MusicOptions(music, 0.5, 0.05, 200) })
            .CutAsync(plan, new Dictionary<int, string> { [1] = take }, folder, Path.Combine(folder, "film.mp4"), TestContext.Current.CancellationToken);

        var before = await LoudnessAsync(film, 500, 700);
        var under = await LoudnessAsync(film, 1800, 2300);
        var after = await LoudnessAsync(film, 3200, 3800);

        // Looped past its four seconds, and down to a tenth under the sentence: twenty decibels.
        Assert.True(before > 0.01, $"The music should be playing before the sentence; RMS {before}.");
        Assert.InRange(under / before, 0.05, 0.16);
        Assert.InRange(after / before, 0.85, 1.15);
    }

    /// <summary>
    /// Why: a "What's new" film is stretches of finished films joined in one encode. On real video the
    /// slate, the stretch of a film with sound, and the end slate must follow one another, the stretch
    /// must be the part asked for and not the film's start, and its sound must stay with its picture.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Joins_stretches_of_films_into_one_with_sound_where_it_belongs()
    {
        await RequireFfmpegAsync();

        var slate = await DrawAsync("slate.mp4", $"color=c=0x0000ff:s={Width}x{Height}:r={Fps}:d=1");
        var green = await DrawAsync("green.mp4", $"color=c=0x00c000:s={Width}x{Height}:r={Fps}:d=2");
        var red = await DrawAsync("red.mp4", $"color=c=0xff0000:s={Width}x{Height}:r={Fps}:d=2");
        var tone = await DrawAsync("tone.wav", "sine=frequency=440:sample_rate=48000:duration=4", audio: true);
        var end = await DrawAsync("end.png", $"color=c=0xffffff:s={Width}x{Height}:d=1", still: true);

        // A story film: two seconds of green, then two of red, with a tone all along.
        var story = Path.Combine(folder, "story.mp4");
        await ExternalTool.RunAsync(
            "ffmpeg",
            ["-v", "error", "-y", "-i", green, "-i", red, "-i", tone,
             "-filter_complex", "[0:v][1:v]concat=n=2:v=1:a=0[v]", "-map", "[v]", "-map", "2:a", "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", "-c:a", "aac", story],
            input: null,
            TestContext.Current.CancellationToken);

        var film = await new Compilation(Options() with { Chapters = [new FilmChapter("New", 0), new FilmChapter("Red", 1000)] }).JoinAsync(
            [
                new CompilationPiece(slate, 0, 1000),
                new CompilationPiece(story, 2000, 4000, HasAudio: true),
                new CompilationPiece(end, 0, 1000, Still: true),
            ],
            Path.Combine(folder, "joined.mp4"),
            TestContext.Current.CancellationToken);

        Assert.True(IsBlue(await PixelAsync(film, 500, 320, 180)), "The slate should come first.");
        Assert.True(IsRed(await PixelAsync(film, 1500, 320, 180)), "The stretch asked for is the red half, not the film's start.");
        Assert.True(IsRed(await PixelAsync(film, 2800, 320, 180)));
        Assert.True(IsWhite(await PixelAsync(film, 3500, 320, 180)), "The end slate should close the film.");
        Assert.InRange(await DurationMsAsync(film), 3900, 4100);

        Assert.True(await LoudnessAsync(film, 200, 800) < 0.005, "The slate has no sound of its own.");
        Assert.True(await LoudnessAsync(film, 1300, 2700) > 0.03, "The stretch keeps its sound.");
        Assert.True(await LoudnessAsync(film, 3300, 3800) < 0.005, "The end slate has no sound of its own.");

        var chapters = await new FilmProbe().ChaptersAsync(film, TestContext.Current.CancellationToken);
        Assert.Equal(["New", "Red"], chapters.Select(c => c.Title));
        Assert.True(await new FilmProbe().HasAudioAsync(film, TestContext.Current.CancellationToken));
        Assert.False(await new FilmProbe().HasAudioAsync(slate, TestContext.Current.CancellationToken));
    }

    private static bool IsBlue((int R, int G, int B) p) => p.B > 180 && p.R < 80 && p.G < 80;

    private static bool IsWhite((int R, int G, int B) p) => p.R > 200 && p.G > 200 && p.B > 200;

    /// <summary>
    /// Why: narration and music are added together, and a loud word over loud music passes full scale —
    /// a click the viewer hears. Measured on a real film: nearly full-scale narration over full-scale
    /// music, left unducked, adds up to nearly twice full scale and is clipped; the limiter after the mix
    /// holds every sample at its limit instead, and the sound is still there.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Keeps_loud_narration_over_music_under_full_scale()
    {
        await RequireFfmpegAsync();

        var take = await DrawAsync("take.mp4", $"color=c=0x202830:s={Width}x{Height}:r={Fps}:d=3");
        var music = await DrawAsync("loud-theme.wav", "sine=frequency=220:sample_rate=48000:duration=3,volume=8", audio: true);
        await DrawAsync("loud-voice.wav", "sine=frequency=330:sample_rate=48000:duration=2,volume=7", audio: true);

        var plan = new FilmPlan([new FilmSegment(1, 0, 3000)], [new PlacedClip(1, "loud-voice.wav", 500, 2000, "…")], [], 3000);

        var film = await new Cutter(Options() with { Music = new MusicOptions(music, 1, 1, 0) })
            .CutAsync(plan, new Dictionary<int, string> { [1] = take }, folder, Path.Combine(folder, "loud.mp4"), TestContext.Current.CancellationToken);

        var pcm = await ExternalTool.RunBytesAsync(
            "ffmpeg",
            ["-v", "error", "-i", film, "-vn", "-ac", "1", "-ar", "48000", "-f", "f32le", "-"],
            TestContext.Current.CancellationToken);

        var peak = 0.0;

        for (var i = 0; i + 4 <= pcm.Length; i += 4)
            peak = Math.Max(peak, Math.Abs(BitConverter.ToSingle(pcm, i)));

        // The limit is -0.5 dBFS (0.944); the AAC encoder may overshoot it a little. Without the limiter
        // the sum is clipped hard and decodes at full scale (0.99998 measured), so 0.97 tells them apart.
        Assert.True(peak < 0.97, $"The sound peaks at {peak}: past the limit, clipped at full scale.");
        Assert.True(peak > 0.7, $"The sound peaks at {peak}; the limiter should hold it down, not take it away.");
        Assert.True(await LoudnessAsync(film, 1000, 2000) > 0.3, "Narration and music should still be loud together.");
    }

    /// <summary>The root mean square of the film's sound between two moments, from 0 to 1.</summary>
    private static Task<double> LoudnessAsync(string film, int fromMs, int toMs)
        => FfmpegFilm.LoudnessAsync(film, fromMs, toMs);

    private static CutOptions Options() => new()
    {
        Width = Width,
        Height = Height,
        Fps = Fps,
        Preset = "ultrafast",
    };

    private static bool IsRed((int R, int G, int B) p) => p.R > 180 && p.G < 80 && p.B < 80;

    private static bool IsSlate((int R, int G, int B) p) => p.R is > 10 and < 35 && p.G is > 12 and < 35 && p.B is > 15 and < 40;

    private static bool IsBackground((int R, int G, int B) p) => p.R is > 22 and < 50 && p.G is > 30 and < 56 && p.B is > 36 and < 64;

    private Task<string> DrawAsync(string name, string source, bool still = false, bool audio = false)
        => FfmpegFilm.DrawAsync(folder, name, source, still, audio);

    /// <summary>One pixel of one frame, as ffmpeg decodes it.</summary>
    private static Task<(int R, int G, int B)> PixelAsync(string film, int atMs, int x, int y)
        => FfmpegFilm.PixelAsync(film, atMs, x, y);

    private static Task<int> DurationMsAsync(string film) => FfmpegFilm.DurationMsAsync(film);

    /// <inheritdoc cref="FfmpegFilm.RequireAsync"/>
    internal static Task RequireFfmpegAsync() => FfmpegFilm.RequireAsync();
}

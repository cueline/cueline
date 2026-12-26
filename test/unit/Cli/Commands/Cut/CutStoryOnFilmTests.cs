using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary>
/// <c>cueline cut</c> from end to end: a project folder with what the test and the recorder leave in it —
/// <c>steps.json</c>, <c>timeline.json</c>, <c>voice.json</c> and a recording, here drawn by ffmpeg — cut into finished films
/// with their cards, subtitles and guide. The parts are tested on their own; that the command puts them
/// together, once per language, only a whole cut can show. Skipped, not failed, where ffmpeg or Chromium
/// is not installed.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed class CutStoryOnFilmTests : IDisposable
{
    private const string Slug = "adding-a-note";

    private const string Project = """
        {
          "languages": ["en", "pl"],
          "test": { "command": "not-run-by-a-cut" },
          "paths": { "films": "films" },
          "capture": { "width": 640, "height": 360 },
          "encoding": { "fps": 30, "preset": "ultrafast", "secretScan": { "mode": "off" } },
          "look": {
            "opening": { "card": { "seconds": 1 } },
            "closing": { "card": { "seconds": 1, "fadeMs": 0 } }
          }
        }
        """;

    private const string Steps = """
        {
          "cueline": "0.1",
          "slug": "adding-a-note",
          "order": 1,
          "skipUntilStep": 0,
          "perLanguage": false,
          "languages": ["en", "pl"],
          "titles": { "en": "Adding a note", "pl": "Dodawanie notatki" },
          "steps": [
            { "n": 1, "kind": "action", "lines": { "en": { "chapter": "Start", "cues": ["Open the notes."] }, "pl": { "chapter": "Początek", "cues": ["Otwórz notatki."] } } },
            { "n": 2, "kind": "still", "lines": { "en": { "cues": ["The note is there."] }, "pl": { "cues": ["Notatka już jest."] } } }
          ]
        }
        """;

    // The clapperboard for half a second, then a second and a half of each step.
    private const string Timeline = """
        {
          "cueline": "0.1",
          "takes": [
            {
              "n": 0,
              "video": "take-0.mp4",
              "closedAtMs": 3500,
              "slateEndedAtMs": 500,
              "steps": [
                { "n": 1, "startMs": 500, "actionEndMs": 1000, "endMs": 2000 },
                { "n": 2, "startMs": 2000, "actionEndMs": 2000, "endMs": 3500 }
              ],
              "cuts": []
            }
          ]
        }
        """;

    // The same short clip read at both steps, in both languages.
    private const string Voice = """
        {
          "cueline": "0.1",
          "slug": "adding-a-note",
          "languages": {
            "en": { "voice": "test", "steps": [ { "n": 1, "ms": 800, "clips": [ { "file": "clip.wav", "ms": 800 } ] }, { "n": 2, "ms": 800, "clips": [ { "file": "clip.wav", "ms": 800 } ] } ] },
            "pl": { "voice": "test", "steps": [ { "n": 1, "ms": 800, "clips": [ { "file": "clip.wav", "ms": 800 } ] }, { "n": 2, "ms": 800, "clips": [ { "file": "clip.wav", "ms": 800 } ] } ] }
          },
          "longestPerStep": { "1": 800, "2": 800 }
        }
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public CutStoryOnFilmTests()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), Project);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is not worth failing a test over.
        }
    }

    /// <summary>
    /// Why: one recording makes a film per language. Each opens on its title card, shows the recording
    /// without the clapperboard, ends on the end slate, is narrated, and has
    /// its own subtitles and guide beside it.
    /// </summary>
    [Fact]
    public async Task One_recording_is_cut_into_a_dressed_film_per_language()
    {
        await FfmpegFilm.RequireAsync();

        var workspace = await RecordedAsync(clapperboard: true);

        using (new ConsoleCapture(_root))
            await CutAsync(workspace, language: null);

        foreach (var (language, sentence) in new[] { ("en", "Open the notes."), ("pl", "Otwórz notatki.") })
        {
            var film = Film(language);

            Assert.InRange(await FfmpegFilm.DurationMsAsync(film), 4800, 5200);
            Assert.False(IsRecording(await FfmpegFilm.PixelAsync(film, 500, 5, 5)), "The title card should come first.");
            Assert.True(IsRecording(await FfmpegFilm.PixelAsync(film, 1200, 5, 5)), "The recording should follow the card, without its clapperboard.");
            Assert.True(IsRecording(await FfmpegFilm.PixelAsync(film, 3800, 5, 5)), "The recording should play to its end.");
            Assert.False(IsRecording(await FfmpegFilm.PixelAsync(film, 4600, 5, 5)), "The end slate should close the film.");
            Assert.True(await FfmpegFilm.LoudnessAsync(film, 1000, 4000) > 0.01, "The narration should be heard over the recording.");
            Assert.Contains(sentence, await File.ReadAllTextAsync(Path.ChangeExtension(film, ".srt"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
            Assert.NotEmpty(Directory.GetFiles(Path.GetDirectoryName(film)!, "*.md"));
        }
    }

    /// <summary>Why: <c>--lang</c> cuts one language and leaves the others as they are.</summary>
    [Fact]
    public async Task One_language_asked_for_is_the_only_one_cut()
    {
        await FfmpegFilm.RequireAsync();

        var workspace = await RecordedAsync(clapperboard: true);

        using (new ConsoleCapture(_root))
            await CutAsync(workspace, Language.Parse("pl"));

        Assert.True(File.Exists(Film("pl")));
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "films"), "*.mp4", SearchOption.AllDirectories));
    }

    /// <summary>Why: without the clapperboard there is nothing to line the film up against, so no film is made.</summary>
    [Fact]
    public async Task A_recording_without_its_clapperboard_stops_the_cut()
    {
        await FfmpegFilm.RequireAsync();

        var workspace = await RecordedAsync(clapperboard: false);

        using var console = new ConsoleCapture(_root);

        var thrown = await Assert.ThrowsAsync<RenderException>(() => CutAsync(workspace, language: null));

        Assert.StartsWith($"The clapperboard is not in take 0 of '{Slug}'.", thrown.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_root, "films")) && Directory.GetFiles(Path.Combine(_root, "films"), "*.mp4", SearchOption.AllDirectories).Length > 0);
    }

    /// <summary>
    /// Why: subtitles are published beside the film, so under "fail" a secret in them must leave neither.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_secret_in_the_subtitles_fails_the_cut_under_fail()
    {
        await FfmpegFilm.RequireAsync();

        await File.WriteAllTextAsync(
            Path.Combine(_root, ProjectConfig.FileName),
            Project.Replace("\"mode\": \"off\"", "\"mode\": \"fail\"", StringComparison.Ordinal),
            TestContext.Current.CancellationToken);

        var workspace = await RecordedAsync(clapperboard: true);

        await File.WriteAllTextAsync(
            Path.Combine(workspace.ArtifactsFor(Slug), StepsFile.FileName),
            Steps.Replace("Open the notes.", "Write to jane.doe@contoso-demo.net.", StringComparison.Ordinal),
            TestContext.Current.CancellationToken);

        using var console = new ConsoleCapture(_root);

        var thrown = await Assert.ThrowsAsync<RenderException>(() => CutAsync(workspace, Language.Parse("en")));

        Assert.Contains("Files beside the film may show secrets", thrown.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Path.Combine(_root, "films"), "*.vtt", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(Path.Combine(_root, "films"), "*.srt", SearchOption.AllDirectories));
    }

    /// <summary>
    /// Why: marking the narration as AI is the creator's choice: unanswered marks it, "no" leaves both the
    /// file's tags and the description's sentence out, and a silent film has nothing to mark.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData(null, true, true)]
    [InlineData("true", true, true)]
    [InlineData("false", true, false)]
    [InlineData("true", false, false)]
    public async Task The_narration_is_marked_as_the_project_says(string? setting, bool narrated, bool marked)
    {
        await FfmpegFilm.RequireAsync();
        var voiced = "\"voices\": { \"en\": { \"engine\": \"piper\", \"voice\": \"en_US-ljspeech-high\" } }, "
            + (setting is null ? string.Empty : $"\"markAiNarration\": {setting}, ");
        await File.WriteAllTextAsync(
            Path.Combine(_root, ProjectConfig.FileName),
            Project.Replace("\"test\":", voiced + "\"test\":", StringComparison.Ordinal),
            TestContext.Current.CancellationToken);
        var workspace = await RecordedAsync(clapperboard: true);

        if (!narrated)
            File.Delete(Path.Combine(workspace.ArtifactsFor(Slug), VoiceFile.FileName));

        using var console = new ConsoleCapture(_root);

        await CutAsync(workspace, Language.Parse("en"));

        var narrators = await new Cueline.Render.FilmProbe().NarratorsAsync(Film("en"), TestContext.Current.CancellationToken);
        var beside = string.Concat(Directory
            .GetFiles(Path.Combine(_root, "films"), "*" + Cueline.Render.FilmDescription.Extension, SearchOption.AllDirectories)
            .Select(File.ReadAllText));

        Assert.Equal(marked ? 1 : 0, narrators.Count);
        Assert.Equal(marked, beside.Contains("AI-generated", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: the description and the guide repeat the narration, so under "fail" they go with it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Under_fail_no_file_beside_the_film_keeps_the_secret()
    {
        await FfmpegFilm.RequireAsync();
        await File.WriteAllTextAsync(
            Path.Combine(_root, ProjectConfig.FileName),
            Project.Replace("\"mode\": \"off\"", "\"mode\": \"fail\"", StringComparison.Ordinal),
            TestContext.Current.CancellationToken);
        var workspace = await RecordedAsync(clapperboard: true);
        await File.WriteAllTextAsync(
            Path.Combine(workspace.ArtifactsFor(Slug), StepsFile.FileName),
            Steps.Replace("Open the notes.", "Write to jane.doe@contoso-demo.net.", StringComparison.Ordinal),
            TestContext.Current.CancellationToken);
        using var console = new ConsoleCapture(_root);

        await Assert.ThrowsAsync<RenderException>(() => CutAsync(workspace, Language.Parse("en")));

        Assert.All(
            Directory.GetFiles(Path.Combine(_root, "films"), "*", SearchOption.AllDirectories)
                .Where(f => Path.GetExtension(f) is ".md" or ".html" or ".txt" or ".vtt" or ".srt"),
            f => Assert.DoesNotContain("jane.doe", File.ReadAllText(f), StringComparison.Ordinal));
    }

    private static async Task CutAsync(Workspace workspace, Language? language)
    {
        try
        {
            await Cut.CutAsync(workspace, Slug, language, [], cancel: TestContext.Current.CancellationToken);
        }
        catch (PlaywrightException ex) when (ex.Message.Contains("Executable doesn't exist", StringComparison.Ordinal))
        {
            Assert.Skip("Chromium is not installed for Playwright on this machine.");
        }
    }

    /// <summary>The project as it is after the story was recorded: its steps, its timeline and one take.</summary>
    private async Task<Workspace> RecordedAsync(bool clapperboard)
    {
        var workspace = Workspace.ForProject(_root);
        var work = workspace.ArtifactsFor(Slug);
        var record = Path.Combine(work, ContractEnvironment.RecordFolder);

        Directory.CreateDirectory(record);
        await File.WriteAllTextAsync(Path.Combine(work, StepsFile.FileName), Steps, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(work, TimelineFile.FileName), Timeline, TestContext.Current.CancellationToken);

        await File.WriteAllTextAsync(Path.Combine(work, VoiceFile.FileName), Voice, TestContext.Current.CancellationToken);
        await FfmpegFilm.DrawAsync(work, "clip.wav", "sine=frequency=440:sample_rate=48000:duration=0.8", audio: true);

        var head = clapperboard ? "0xff00ff" : "0x00c000";

        await FfmpegFilm.DrawAsync(
            record, "take-0.mp4",
            $"color=c={head}:s=640x360:r=30:d=0.5[a];color=c=0x00c000:s=640x360:r=30:d=3[b];[a][b]concat=n=2:v=1:a=0");

        return workspace;
    }

    private string Film(string language)
        => Assert.Single(Directory.GetFiles(Path.Combine(_root, "films", Slug, language), "*.mp4"));

    /// <summary>The green the recording is drawn in, which no card or slate has.</summary>
    private static bool IsRecording((int R, int G, int B) p) => p.G > 150 && p.R < 80 && p.B < 80;
}

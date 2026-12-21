using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>What speak and cut say about a run, and the words a card is drawn with.</summary>
[Collection(ConsoleCollection.Name)]
public sealed class CutAndSpeakReportsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public CutAndSpeakReportsTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [CuelineStory(Slug = "in-a-line", Line = "admin")]
    private sealed class InALine
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.")];
    }

    [CuelineStory(Slug = "in-no-line")]
    private sealed class InNoLine
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.")];
    }

    /// <summary>
    /// Why: these two numbers are why the cache exists. A run that says "41 already said" is one that
    /// paid for six clips instead of forty-seven; what the voice could not do is said, not hidden.
    /// </summary>
    [Fact]
    public void Speak_says_what_it_cost_and_what_the_voice_could_not_do()
    {
        var voice = new VoiceDocument(Json.FormatVersion, "a-story", new Dictionary<string, VoiceLanguage>(), new Dictionary<string, int> { ["1"] = 61_000, ["2"] = 4_000 });
        var result = new NarrationResult(voice, Cached: 41, Spoken: 6, Characters: 380) { Warnings = ["'Cueline' has no IPA for piper"] };

        using var console = new ConsoleCapture();

        Speak.Report(result);

        Assert.Contains("narration  47 clips · 41 already said · 6 spoken (380 characters) · 01:05", console.Out, StringComparison.Ordinal);
        Assert.Contains("pronounce  'Cueline' has no IPA for piper", console.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Speak_prunes_the_cache_after_it_and_says_how_much_went()
    {
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), """{ "languages": ["en"], "cache": { "retentionDays": 30 } }""");
        var config = ProjectConfig.Load(_root);
        var paths = ProjectPaths.For(_root, config);
        Assert.True(paths.EnsureCache());
        var old = Path.Combine(paths.Speech, new string('a', 64) + "-piper-en_us-amy-medium.onnx-en.wav");
        Directory.CreateDirectory(paths.Speech);
        File.WriteAllText(old, "x");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-60));

        using var console = new ConsoleCapture();

        Speak.Prune(new Workspace(_root, config, paths, null, null));

        Assert.False(File.Exists(old));
        Assert.Contains("cache      1 unused file(s) removed", console.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void Speak_prunes_quietly_when_nothing_is_old()
    {
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), """{ "languages": ["en"] }""");
        var config = ProjectConfig.Load(_root);

        using var console = new ConsoleCapture();

        Speak.Prune(new Workspace(_root, config, ProjectPaths.For(_root, config), null, null));

        Assert.Equal(string.Empty, console.Out);
    }

    [Fact]
    public void Cut_says_how_well_the_browser_kept_up_for_each_take_that_counted_its_frames()
    {
        var timeline = new TimelineDocument(Json.FormatVersion,
        [
            new TimelineTakeEntry(0, "take-0.mkv", 1000, [], [], Frames: new TimelineFramesEntry(30, 290, 2, 11, 140)),
            new TimelineTakeEntry(1, "take-1.webm", 1000, [], []),
        ]);
        using var output = new StringWriter();

        Cut.ReportFrames(timeline, "pl", output);

        var said = output.ToString();
        Assert.Contains("frames pl     take 0: 290 from the browser at 30 fps · 2 dropped · 11 repeated · longest gap 140 ms", said, StringComparison.Ordinal);
        Assert.DoesNotContain("take 1", said, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, "every 1st frame")]
    [InlineData(2, "every 2nd frame")]
    [InlineData(3, "every 3rd frame")]
    [InlineData(4, "every 4th frame")]
    [InlineData(11, "every 11th frame")]
    public void A_stutter_names_its_beat_in_words(int every, string said)
    {
        var report = new SmoothnessReport(100, 80, [new Stutter(1_000, 2_000, 5, every)], []);

        Assert.Contains(said, Cut.SmoothnessProblem(report, StorySlug.Parse("a-story"), Language.Parse("en")), StringComparison.Ordinal);
    }

    [Fact]
    public void Names_at_most_five_places_and_counts_the_rest()
    {
        var report = new SmoothnessReport(
            100, 80,
            [.. Enumerable.Range(0, 7).Select(i => new Stutter(i * 1_000, i * 1_000 + 500, 3, 2))],
            [.. Enumerable.Range(0, 6).Select(i => new Freeze(i * 1_000, 200))]);

        var said = Cut.SmoothnessProblem(report, StorySlug.Parse("a-story"), Language.Parse("en"));

        Assert.Contains("and 2 more.", said.Replace(";", ".", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("and 1 more", said, StringComparison.Ordinal);
    }

    [Fact]
    public void A_card_says_the_storys_line_and_number_in_its_language()
    {
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), """{ "languages": ["en"], "lines": { "admin": {}, "staff": { "default": true } } }""");
        var config = ProjectConfig.Load(_root);

        var inALine = Cut.WordsFor(config, StepsFile.ToDocument(StoryReader.Read(typeof(InALine))), "3", "Title", "en", "Text");
        var inNoLine = Cut.WordsFor(config, StepsFile.ToDocument(StoryReader.Read(typeof(InNoLine))), null, "Other", "en", null);

        Assert.Equal(new Dressing.CardWords("Title", "in-a-line", "en", "3", "admin", "Text"), inALine);
        Assert.Equal(new Dressing.CardWords("Other", "in-no-line", "en", string.Empty, "staff", null), inNoLine);
    }
}

using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>Notices said while a story is narrated, and who voice.json says read it.</summary>
[Collection(ConsoleCollection.Name)]
public sealed class VoiceNoticeTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public VoiceNoticeTests() => Directory.CreateDirectory(_temp);

    public void Dispose() => _temp.Dispose();

    [Theory]
    [InlineData(CloudEngines.Windows)]
    [InlineData(CloudEngines.OpenAi)]
    public async Task The_publishing_notice_is_said_once_per_render(string engine)
    {
        using var console = new ConsoleCapture();
        var notice = engine == CloudEngines.Windows ? WindowsSpeechEngine.PublishingNotice : CloudEngines.OpenAiNotice;

        var result = await SpeakAsync(engine, _ => new Engine());

        Assert.Single(console.Error.Split('\n'), l => l.Contains(notice, StringComparison.Ordinal));
        Assert.Equal([new VoiceNarrator(engine, "a-voice")], result.Voice.Languages["pl"].Narrators);
    }

    /// <summary>Why: text a person chose to keep on this computer must never go to a cloud instead.</summary>
    [Theory]
    [InlineData("piper")]
    [InlineData(CloudEngines.CuelineVoice)]
    public async Task A_local_narrator_that_fails_is_not_replaced_by_another(string engine)
    {
        var asked = new List<string>();

        await Assert.ThrowsAsync<RenderException>(() => SpeakAsync(engine, name =>
        {
            asked.Add(name);
            return new Engine { Fails = true };
        }));

        Assert.Equal([engine], asked.Distinct());
    }

    private Task<NarrationResult> SpeakAsync(string engine, Func<string, ISpeechEngine> engines)
    {
        var (english, polish) = (Language.Parse("en"), Language.Parse("pl"));
        var narrator = new Narrator(
            new RenderConfig
            {
                Languages = [english, polish],
                Voices = new Dictionary<Language, VoiceChoice> { [english] = new(engine, "a-voice"), [polish] = new(engine, "a-voice") },
                CacheDirectory = Path.Combine(_temp, "cache"),
            },
            engines: engines,
            probe: new Probe(),
            cache: new SpeechCache(Path.Combine(_temp, "cache")));
        var lines = new Dictionary<string, LineEntry> { ["en"] = new(null, ["One."]), ["pl"] = new(null, ["Jeden."]) };
        var steps = new StepsDocument(
            Json.FormatVersion, "a-story", 0, 0, false, ["en", "pl"], new Dictionary<string, string> { ["en"] = "A story" },
            [new StepEntry(1, "action", lines)]);

        return narrator.SpeakAsync(steps, Path.Combine(_temp, "out"), TestContext.Current.CancellationToken);
    }

    private sealed class Engine : ISpeechEngine
    {
        public bool Fails { get; init; }

        public string Extension => "wav";

        public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken ct)
            => Fails ? throw new RenderException("not running") : File.WriteAllTextAsync(outputPath, text, ct);
    }

    private sealed class Probe : IDurationProbe
    {
        public Task<int> MeasureAsync(string path, CancellationToken ct) => Task.FromResult(100);
    }
}

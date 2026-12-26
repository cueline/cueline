using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>Saying that the narration's text leaves the machine.</summary>
[Collection(ConsoleCollection.Name)]
public sealed class CloudNoticeTests : IDisposable
{
    private const string Notice = "narration text is sent to Azure AI Speech";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public void Dispose() => Directory.Delete(folder, recursive: true);

    /// <summary>Why: once is a notice, once a sentence is noise — and a sentence from the cache is sent nowhere.</summary>
    [Fact]
    public async Task A_cloud_engine_is_named_once_and_not_when_the_cache_answers()
    {
        using var console = new ConsoleCapture();

        await SpeakAsync("first");

        Assert.Single(console.Error.Split('\n'), l => l.Contains(Notice, StringComparison.Ordinal));

        var before = console.Error.Length;

        await SpeakAsync("second");

        Assert.DoesNotContain(Notice, console.Error[before..]);
    }

    private Task SpeakAsync(string output)
    {
        var english = Language.Parse("en");
        var narrator = new Narrator(
            new RenderConfig
            {
                Languages = [english],
                Voices = new Dictionary<Language, VoiceChoice> { [english] = new(CloudEngines.Azure, "en-US-Test") },
                CacheDirectory = Path.Combine(folder, "cache"),
            },
            engines: _ => new Engine(),
            probe: new Probe(),
            cache: new SpeechCache(Path.Combine(folder, "cache")));

        var steps = new StepsDocument(
            Json.FormatVersion, "a-story", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "A story" },
            [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, ["One.", "Two."]) })]);

        return narrator.SpeakAsync(steps, Path.Combine(folder, output), TestContext.Current.CancellationToken);
    }

    private sealed class Engine : ISpeechEngine
    {
        public string Extension => "wav";

        public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken ct)
            => File.WriteAllTextAsync(outputPath, text, ct);
    }

    private sealed class Probe : IDurationProbe
    {
        public Task<int> MeasureAsync(string path, CancellationToken ct) => Task.FromResult(100);
    }
}

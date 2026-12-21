using System.Net;

using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// A voice that refuses an SSML element its service documents — phonemes in a locale without them,
/// a language switch on a voice that has none — must not stop a render halfway through. The paragraph
/// is said once more with that element as text, and the report says so.
/// </summary>
public sealed class SsmlFallbackTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Why: Azure answers HTTP 400 to phonemes it does not take. The render goes on: the paragraph is
    /// asked for again with the word as its "say" (an alias, which every voice reads), the clip is kept
    /// under the key of what it actually says — so it is never mistaken for the phoneme clip — and the
    /// warning names the voice and the element. On the next run the refusal (which costs nothing)
    /// leads straight to that clip, so nothing is paid for twice.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Azure_says_it_again_without_the_phoneme_and_reports_it()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.BadRequest, """{ "error": "phoneme not supported" }""")
            .Audio()
            .Answer(HttpStatusCode.BadRequest, """{ "error": "phoneme not supported" }""");
        var azure = new AzureSpeechEngine(
            FakeHttp.Secrets(new() { ["CUELINE_AZURE_SPEECH_KEY"] = "k", ["CUELINE_AZURE_SPEECH_REGION"] = "westeurope" }), http.Client, FakeHttp.NoWait());
        var voice = new VoiceChoice("azure", "pl-PL-AgnieszkaNeural");

        var first = await Narrator(azure, voice).SpeakAsync(Steps("Otwórz okno MEPS-A."), Path.Combine(folder, "1"), Ct);
        var second = await Narrator(azure, voice).SpeakAsync(Steps("Otwórz okno MEPS-A."), Path.Combine(folder, "2"), Ct);

        Assert.Contains("<phoneme", http.Requests[0].Body, StringComparison.Ordinal);
        Assert.DoesNotContain("<phoneme", http.Requests[1].Body, StringComparison.Ordinal);
        Assert.Contains("<sub alias=\"Meps A\">MEPS-A</sub>", http.Requests[1].Body, StringComparison.Ordinal);

        var warning = Assert.Single(first.Warnings);
        Assert.Contains("'pl-PL-AgnieszkaNeural'", warning, StringComparison.Ordinal);
        Assert.Contains("<phoneme>", warning, StringComparison.Ordinal);

        Assert.Equal(1, first.Spoken);
        Assert.True(File.Exists(Path.Combine(folder, "cache", $"{SpeechKey.For("Otwórz okno Meps A.", "azure", voice.CacheVoice, "pl")}.mp3")));

        Assert.Equal(0, second.Spoken);
        Assert.Equal(1, second.Cached);
        Assert.Equal(3, http.Requests.Count);
    }

    /// <summary>
    /// Why: Google answers the same way and is handled the same way: the refusal of a request carrying
    /// &lt;phoneme&gt; is told apart from any other 400, so the narrator can say it again as text.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Google_tells_a_refused_element_apart_from_any_other_refusal()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.BadRequest, """{ "error": { "message": "Invalid SSML" } }""")
            .Answer(HttpStatusCode.OK, """{ "audioContent": "SUQzLWZha2U=" }""");
        var google = new GoogleSpeechEngine(FakeHttp.Secrets(new() { ["CUELINE_GOOGLE_TTS_API_KEY"] = "k" }), http.Client, FakeHttp.NoWait());
        var voice = new VoiceChoice("google", "pl-PL-Wavenet-A");
        var line = SpeechAdapter.Adapt(Directives.Read("Okno MEPS-A.", Language.Parse("pl"), LexiconTests.Polish), google.CapabilitiesFor(voice), Language.Parse("pl"), "google");

        var refused = await Assert.ThrowsAsync<SsmlRejectedException>(
            () => google.SpeakAsync(new SpeechRequest(line, voice, Language.Parse("pl"), Path.Combine(folder, "a.mp3")), Ct));
        await google.SpeakAsync(new SpeechRequest(line.Downgraded(), voice, Language.Parse("pl"), Path.Combine(folder, "b.mp3")), Ct);

        Assert.Equal(["phoneme"], refused.Elements);
        Assert.Contains(
            "<sub alias=\"Meps A\">MEPS-A</sub>",
            System.Text.Json.Nodes.JsonNode.Parse(http.Requests[1].Body!)!["input"]!["ssml"]!.GetValue<string>(),
            StringComparison.Ordinal);
        Assert.Equal("Okno Meps A.", line.Downgraded().Canonical);
    }

    private Narrator Narrator(ISpeechEngine engine, VoiceChoice voice)
        => new(
            new RenderConfig
            {
                Languages = [Language.Parse("pl")],
                Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("pl")] = voice },
                Lexicon = LexiconTests.Polish,
                CacheDirectory = Path.Combine(folder, "cache"),
            },
            engines: _ => engine,
            probe: new Second(),
            cache: new SpeechCache(Path.Combine(folder, "cache")));

    private static StepsDocument Steps(string cue) => new(
        Json.FormatVersion, "fallback", 0, 0, false, ["pl"],
        new Dictionary<string, string> { ["pl"] = "Zapas" },
        [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["pl"] = new(null, [cue]) })]);

    private sealed class Second : IDurationProbe
    {
        public Task<int> MeasureAsync(string path, CancellationToken cancellationToken) => Task.FromResult(1000);
    }

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);

        GC.SuppressFinalize(this);
    }
}

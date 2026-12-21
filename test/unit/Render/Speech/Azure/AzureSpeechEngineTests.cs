using System.Net;

using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

public sealed class AzureSpeechEngineTests : IDisposable
{
    private const string Key = "azure-test-key-0000";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: "engine": "azure" has to work with no script at all — the request Azure's REST API takes:
    /// the regional host, the key in Ocp-Apim-Subscription-Key, the MP3 format the films were always
    /// made in, and SSML naming the voice and its locale. A voice with no settings is sent with no
    /// prosody, exactly as plain as it always was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Sends_the_sentence_as_ssml_to_the_region_with_the_key()
    {
        var http = new FakeHttp().Audio();
        var output = Path.Combine(folder, "clip.mp3");

        await Engine(http).SpeakAsync("Open the list.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), output, Ct);

        var request = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://westeurope.tts.speech.microsoft.com/cognitiveservices/v1", request.Uri.ToString());
        Assert.Equal(Key, request.Headers["Ocp-Apim-Subscription-Key"]);
        Assert.Equal("audio-24khz-96kbitrate-mono-mp3", request.Headers["X-Microsoft-OutputFormat"]);
        Assert.StartsWith("application/ssml+xml", request.Headers["Content-Type"]);
        Assert.Contains("cueline", request.Headers["User-Agent"]);
        Assert.Contains("xml:lang=\"en-US\"", request.Body);
        Assert.Contains("<voice name=\"en-US-AvaNeural\">Open the list.</voice>", request.Body);
        Assert.DoesNotContain("prosody", request.Body);
        Assert.True(File.ReadAllBytes(output).Length > 0);
    }

    /// <summary>
    /// Why: the narrator of the Cueline films reads 8% slower than the voice's own pace, and some
    /// projects want a style ("cheerful"). Both have to reach Azure as SSML Azure understands —
    /// prosody rate and mstts:express-as — and a sentence with an ampersand or angle brackets must
    /// arrive as text to say, not as broken SSML Azure answers with 400.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Puts_the_rate_and_the_style_in_the_ssml_and_escapes_the_text()
    {
        var http = new FakeHttp().Audio();
        var voice = new VoiceChoice("azure", "pl-PL-AgnieszkaNeural") { Rate = "-8%", Style = "cheerful" };

        await Engine(http).SpeakAsync("Tom & Jerry <3", voice, Language.Parse("pl"), Path.Combine(folder, "clip.mp3"), Ct);

        var body = Assert.Single(http.Requests).Body!;
        Assert.Contains("xml:lang=\"pl-PL\"", body);
        Assert.Contains("<mstts:express-as style=\"cheerful\"><prosody rate=\"-8%\">Tom &amp; Jerry &lt;3</prosody></mstts:express-as>", body);
    }

    /// <summary>
    /// Why: a missing key has to be one sentence that says exactly what to type and where — the
    /// environment variable's name and the user-secrets command — before anything is sent. The
    /// old setup ("what is this magic string?") was impossible to follow without it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Says_where_to_put_a_missing_key_and_sends_nothing()
    {
        var http = new FakeHttp();
        var engine = new AzureSpeechEngine(FakeHttp.Secrets([]), http.Client, FakeHttp.NoWait());

        var error = await Assert.ThrowsAsync<RenderException>(
            () => engine.SpeakAsync("Hello.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct));

        Assert.Contains("CUELINE_AZURE_SPEECH_KEY", error.Message);
        Assert.Contains("dotnet user-secrets set CUELINE_AZURE_SPEECH_KEY", error.Message);
        Assert.Contains("--id cueline", error.Message);
        Assert.Empty(http.Requests);
    }

    /// <summary>
    /// Why: a refused key (HTTP 401) is nearly always a key from another region, and the message has
    /// to say so — naming both settings — while never printing the key itself, which would end up in
    /// a CI log.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Explains_a_refused_key_without_printing_it()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.Unauthorized, "{\"error\":{\"message\":\"Access denied\"}}");

        var error = await Assert.ThrowsAsync<RenderException>(
            () => Engine(http).SpeakAsync("Hello.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct));

        Assert.Contains("HTTP 401", error.Message);
        Assert.Contains("CUELINE_AZURE_SPEECH_KEY", error.Message);
        Assert.Contains("CUELINE_AZURE_SPEECH_REGION", error.Message);
        Assert.DoesNotContain(Key, error.Message);
    }

    /// <summary>
    /// Why: the free tier allows 20 requests a minute and a render asks for sentence after sentence.
    /// HTTP 429 has to be waited out and asked again, not turned into a failed render.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Waits_and_asks_again_when_azure_is_busy()
    {
        var waited = new List<TimeSpan>();
        var http = new FakeHttp().Answer(HttpStatusCode.TooManyRequests, "{}").Audio();
        var engine = new AzureSpeechEngine(Secrets(), http.Client, FakeHttp.NoWait(waited));

        await engine.SpeakAsync("Hello.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct);

        Assert.Equal(2, http.Requests.Count);
        Assert.Single(waited);
    }

    /// <summary>
    /// Why: "cueline voices --lang pl" has to list only the voices that read Polish, by the name that
    /// goes in "voice" (ShortName), so choosing one is a copy and a paste.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Lists_the_voices_for_one_language()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.OK, """
            [
              { "ShortName": "en-US-AvaNeural", "Locale": "en-US", "Gender": "Female", "LocalName": "Ava" },
              { "ShortName": "pl-PL-MarekNeural", "Locale": "pl-PL", "Gender": "Male", "LocalName": "Marek" },
              { "ShortName": "pl-PL-ZofiaNeural", "Locale": "pl-PL", "Gender": "Female", "LocalName": "Zofia", "StyleList": ["calm"] }
            ]
            """);

        var voices = await Engine(http).ListVoicesAsync("pl", Ct);

        Assert.Equal(["pl-PL-MarekNeural", "pl-PL-ZofiaNeural"], voices.Select(v => v.Id));
        Assert.Contains("calm", voices[1].Description);
        Assert.Equal("https://westeurope.tts.speech.microsoft.com/cognitiveservices/voices/list", Assert.Single(http.Requests).Uri.ToString());
    }

    /// <summary>
    /// Why: the region becomes part of a host name. A value that is not one word ("West Europe",
    /// a URL) is refused with the setting named instead of sending the key somewhere unexpected.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Refuses_a_region_that_is_not_a_region_name()
    {
        var http = new FakeHttp();
        var secrets = FakeHttp.Secrets(new() { ["CUELINE_AZURE_SPEECH_KEY"] = Key, ["CUELINE_AZURE_SPEECH_REGION"] = "evil.example.com/x" });

        var error = await Assert.ThrowsAsync<RenderException>(
            () => new AzureSpeechEngine(secrets, http.Client, FakeHttp.NoWait())
                .SpeakAsync("Hello.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct));

        Assert.Contains("CUELINE_AZURE_SPEECH_REGION", error.Message);
        Assert.Empty(http.Requests);
    }

    private static AzureSpeechEngine Engine(FakeHttp http) => new(Secrets(), http.Client, FakeHttp.NoWait());

    private static SpeechSecrets Secrets()
        => FakeHttp.Secrets(new() { ["CUELINE_AZURE_SPEECH_KEY"] = Key, ["CUELINE_AZURE_SPEECH_REGION"] = "westeurope" });
}

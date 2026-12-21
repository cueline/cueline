using System.Net;
using System.Text.Json;

using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>"engine": "openai": OpenAI's text to speech, without a paid call — every answer here is a fake.</summary>
public sealed class OpenAiSpeechEngineTests : IDisposable
{
    private const string Key = "sk-test-0000";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// Why: the request is what OpenAI's /v1/audio/speech takes — the key as a bearer token, the model
    /// that reads instructions, the voice, MP3 — and the language is said in the instructions, so a
    /// short sentence is not read in the wrong accent.
    /// </summary>
    [Fact]
    public async Task Sends_the_text_the_voice_and_the_language_with_the_key()
    {
        var http = new FakeHttp().Audio();
        var output = Path.Combine(folder, "clip.mp3");

        await Engine(http).SpeakAsync("Otwórz mapę.", new VoiceChoice("openai", "marin"), Language.Parse("pl"), output, Ct);

        var request = Assert.Single(http.Requests);
        Assert.Equal("https://api.openai.com/v1/audio/speech", request.Uri.ToString());
        Assert.Equal($"Bearer {Key}", request.Headers["Authorization"]);

        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal("gpt-4o-mini-tts", body.RootElement.GetProperty("model").GetString());
        Assert.Equal("Otwórz mapę.", body.RootElement.GetProperty("input").GetString());
        Assert.Equal("marin", body.RootElement.GetProperty("voice").GetString());
        Assert.Equal("mp3", body.RootElement.GetProperty("response_format").GetString());
        Assert.Contains("Polish", body.RootElement.GetProperty("instructions").GetString(), StringComparison.Ordinal);
        Assert.False(body.RootElement.TryGetProperty("speed", out _));
        Assert.True(File.ReadAllBytes(output).Length > 0);
    }

    /// <summary>
    /// Why: the project's rate reaches OpenAI as speed, within what it accepts; a tts-1 model, which
    /// takes no instructions, is sent none; the voice's style is said in the instructions.
    /// </summary>
    [Fact]
    public void Sends_the_speed_and_no_instructions_to_a_model_that_takes_none()
    {
        var older = OpenAiSpeechEngine.Body("x", new VoiceChoice("openai", "nova") { Model = "tts-1-hd", Rate = "+20%" }, Language.Parse("en"));
        var styled = OpenAiSpeechEngine.Body("x", new VoiceChoice("openai", "nova") { Style = "warm" }, Language.Parse("en"));

        Assert.False(older.ContainsKey("instructions"));
        Assert.Equal(1.2, older["speed"]!.GetValue<double>(), 3);
        Assert.Contains("Style: warm.", styled["instructions"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a refused key says which setting to check and never shows the key; a sentence longer than
    /// OpenAI reads is refused before anything is sent or billed.
    /// </summary>
    [Fact]
    public async Task Says_what_to_check_when_refused_and_refuses_a_sentence_too_long()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.Unauthorized, """{ "error": { "message": "Incorrect API key provided." } }""");

        var refused = await Assert.ThrowsAsync<RenderException>(
            () => Engine(http).SpeakAsync("Hi.", new VoiceChoice("openai", "marin"), Language.Parse("en"), Path.Combine(folder, "a.mp3"), Ct));
        var tooLong = await Assert.ThrowsAsync<RenderException>(
            () => Engine(new FakeHttp()).SpeakAsync(new string('a', OpenAiSpeechEngine.MaxCharacters + 1), new VoiceChoice("openai", "marin"), Language.Parse("en"), Path.Combine(folder, "b.mp3"), Ct));

        Assert.Contains("CUELINE_OPENAI_API_KEY", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Key, refused.Message, StringComparison.Ordinal);
        Assert.Contains("4096", tooLong.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: OpenAI lists no voices, so its built-in ones are the catalogue, each speaking every language;
    /// and a machine that already has OPENAI_API_KEY needs nothing more.
    /// </summary>
    [Fact]
    public async Task Lists_the_built_in_voices_and_reads_the_general_key()
    {
        var voices = await new OpenAiSpeechEngine(FakeHttp.Secrets([])).ListVoicesAsync("pl", Ct);
        var http = new FakeHttp().Audio();

        await new OpenAiSpeechEngine(FakeHttp.Secrets(new() { ["OPENAI_API_KEY"] = "sk-general" }), http.Client, FakeHttp.NoWait())
            .SpeakAsync("Hi.", new VoiceChoice("openai", "coral"), Language.Parse("en"), Path.Combine(folder, "c.mp3"), Ct);

        Assert.Contains(voices, v => v.Id == "marin" && v.Language == "any");
        Assert.Equal(OpenAiSpeechEngine.Voices.Count, voices.Count);
        Assert.Equal("Bearer sk-general", Assert.Single(http.Requests).Headers["Authorization"]);
        Assert.Contains(CloudEngines.OpenAi, CloudEngines.Names);
    }

    /// <summary>
    /// Why: an empty answer cached as a clip is a silent gap in every film made from that cache, so it is
    /// refused; and a service still busy after all the waiting says so and that what was said is cached.
    /// </summary>
    [Fact]
    public async Task Refuses_an_empty_answer_and_says_when_it_is_still_busy()
    {
        var empty = new FakeHttp().Answer(HttpStatusCode.OK, []);
        var busy = new FakeHttp();

        for (var i = 0; i < CloudHttp.Attempts; i++)
            busy.Answer(HttpStatusCode.TooManyRequests, "{}");

        var silent = await Assert.ThrowsAsync<RenderException>(
            () => Engine(empty).SpeakAsync("Hi.", new VoiceChoice("openai", "marin"), Language.Parse("en"), Path.Combine(folder, "d.mp3"), Ct));
        var refused = await Assert.ThrowsAsync<RenderException>(
            () => Engine(busy).SpeakAsync("Hi.", new VoiceChoice("openai", "marin"), Language.Parse("en"), Path.Combine(folder, "e.mp3"), Ct));

        Assert.Contains("no audio", silent.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(folder, "d.mp3")));
        Assert.Contains("HTTP 429", refused.Message, StringComparison.Ordinal);
        Assert.Contains("cached", refused.Message, StringComparison.Ordinal);
        Assert.Equal(CloudHttp.Attempts, busy.Requests.Count);
    }

    private static OpenAiSpeechEngine Engine(FakeHttp http)
        => new(FakeHttp.Secrets(new() { ["CUELINE_OPENAI_API_KEY"] = Key }), http.Client, FakeHttp.NoWait());
}

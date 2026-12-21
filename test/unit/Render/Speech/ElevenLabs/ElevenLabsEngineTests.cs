using System.Net;
using System.Text.Json;

using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

public sealed class ElevenLabsEngineTests : IDisposable
{
    private const string Key = "eleven-test-key-0000";
    private const string RachelId = "21m00Tcm4TlvDq8ikWAM";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Why: "engine": "elevenlabs" with a voice id has to send what the ElevenLabs REST API takes —
    /// the id in the path, MP3 44.1 kHz/128 kbit/s, the key in xi-api-key, the text and the default
    /// model eleven_multilingual_v2 — and no voice_settings when the project chose none, so the voice
    /// sounds the way it does on the ElevenLabs site.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Sends_the_text_to_the_voice_id_with_the_key_and_the_default_model()
    {
        var http = new FakeHttp().Audio();
        var output = Path.Combine(folder, "clip.mp3");

        await Engine(http).SpeakAsync("Open the list.", new VoiceChoice("elevenlabs", RachelId), Language.Parse("en"), output, Ct);

        var request = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal($"https://api.elevenlabs.io/v1/text-to-speech/{RachelId}?output_format=mp3_44100_128", request.Uri.ToString());
        Assert.Equal(Key, request.Headers["xi-api-key"]);

        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal("Open the list.", body.RootElement.GetProperty("text").GetString());
        Assert.Equal("eleven_multilingual_v2", body.RootElement.GetProperty("model_id").GetString());
        Assert.False(body.RootElement.TryGetProperty("voice_settings", out _));
        Assert.True(File.ReadAllBytes(output).Length > 0);
    }

    /// <summary>
    /// Why: a voice is easier to choose by name ("Rachel") than by id. The name is looked up once in
    /// the account's voices and every later sentence goes straight to the id — a film is hundreds of
    /// sentences and must not list voices hundreds of times. The model and the rate the project chose
    /// reach ElevenLabs as model_id and voice_settings.speed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Finds_a_voice_by_name_once_and_sends_the_model_and_speed()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.OK, $$"""{ "voices": [ { "voice_id": "{{RachelId}}", "name": "Rachel - calm narrator" } ], "has_more": false }""")
            .Audio()
            .Audio();
        var engine = Engine(http);
        var voice = new VoiceChoice("elevenlabs", "rachel") { Model = "eleven_flash_v2_5", Rate = "-10%" };

        await engine.SpeakAsync("One.", voice, Language.Parse("en"), Path.Combine(folder, "1.mp3"), Ct);
        await engine.SpeakAsync("Two.", voice, Language.Parse("en"), Path.Combine(folder, "2.mp3"), Ct);

        Assert.Equal(3, http.Requests.Count);
        Assert.StartsWith("https://api.elevenlabs.io/v2/voices", http.Requests[0].Uri.ToString());
        Assert.Contains(RachelId, http.Requests[2].Uri.ToString());

        using var body = JsonDocument.Parse(http.Requests[2].Body!);
        Assert.Equal("eleven_flash_v2_5", body.RootElement.GetProperty("model_id").GetString());
        Assert.Equal(0.9, body.RootElement.GetProperty("voice_settings").GetProperty("speed").GetDouble(), 3);
    }

    /// <summary>
    /// Why: a voice name the account does not have is answered with the names it does have — and the
    /// free-plan catch (no library voices over the API) — instead of a bare 404.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Names_the_voices_there_are_when_the_name_is_unknown()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "voices": [ { "voice_id": "aaaaaaaaaaaaaaaaaaaa", "name": "Adam" } ] }""");

        var error = await Assert.ThrowsAsync<RenderException>(
            () => Engine(http).SpeakAsync("Hi.", new VoiceChoice("elevenlabs", "Nobody"), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct));

        Assert.Contains("'Nobody'", error.Message);
        Assert.Contains("Adam", error.Message);
    }

    /// <summary>
    /// Why: a missing key has to name CUELINE_ELEVENLABS_API_KEY and the user-secrets command, and
    /// nothing may be sent without one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Says_where_to_put_a_missing_key_and_sends_nothing()
    {
        var http = new FakeHttp();

        var error = await Assert.ThrowsAsync<RenderException>(
            () => new ElevenLabsEngine(FakeHttp.Secrets([]), http.Client, FakeHttp.NoWait())
                .SpeakAsync("Hi.", new VoiceChoice("elevenlabs", RachelId), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct));

        Assert.Contains("CUELINE_ELEVENLABS_API_KEY", error.Message);
        Assert.Contains("dotnet user-secrets set CUELINE_ELEVENLABS_API_KEY", error.Message);
        Assert.Empty(http.Requests);
    }

    /// <summary>
    /// Why: a refused key or used-up credits come back as 401 with ElevenLabs' own explanation in
    /// "detail". That explanation and the setting's name have to reach the person; the key must not.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Explains_a_refused_key_without_printing_it()
    {
        var http = new FakeHttp().Answer(
            HttpStatusCode.Unauthorized, """{ "detail": { "status": "quota_exceeded", "message": "This request exceeds your quota." } }""");

        var error = await Assert.ThrowsAsync<RenderException>(
            () => Engine(http).SpeakAsync("Hi.", new VoiceChoice("elevenlabs", RachelId), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct));

        Assert.Contains("HTTP 401", error.Message);
        Assert.Contains("exceeds your quota", error.Message);
        Assert.Contains("CUELINE_ELEVENLABS_API_KEY", error.Message);
        Assert.DoesNotContain(Key, error.Message);
    }

    /// <summary>
    /// Why: ELEVENLABS_API_KEY is the name ElevenLabs' own tools use. A machine that already has it
    /// works without a second copy under Cueline's name.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Reads_elevenlabs_own_variable_name_too()
    {
        var http = new FakeHttp().Audio();

        await new ElevenLabsEngine(FakeHttp.Secrets(new() { ["ELEVENLABS_API_KEY"] = "theirs" }), http.Client, FakeHttp.NoWait())
            .SpeakAsync("Hi.", new VoiceChoice("elevenlabs", RachelId), Language.Parse("en"), Path.Combine(folder, "x.mp3"), Ct);

        Assert.Equal("theirs", Assert.Single(http.Requests).Headers["xi-api-key"]);
    }

    /// <summary>
    /// Why: a "&lt;" in the narration itself ("a &lt; b") was taken for the start of a tag whenever a
    /// "&gt;" came later, and every word up to it vanished from the word timings. Only the tags
    /// Cueline sends are skipped.
    /// </summary>
    [Fact]
    public void A_literal_less_than_sign_is_part_of_the_words_not_a_tag()
    {
        var (_, words) = ElevenLabsEngine.Timed(TimedAnswer("a < b <break time=\"0.3s\" /> c > d"), "Rachel");

        Assert.Equal(["a", "<", "b", "c", ">", "d"], words.Select(w => w.Word));
    }

    /// <summary>
    /// Why: a headword with "&amp;", "&lt;" or a quote went into the phoneme tag as it was, and the tag
    /// broke. The word is written as XML, as Azure and Google get it.
    /// </summary>
    [Fact]
    public void A_phoneme_word_is_written_as_xml()
    {
        var line = new SpokenLine([new WordsNode("Open "), new PhonemeNode("Vexo & <Grux> \"Zorbic\"", "ˈvɛkso", "Vexo")]);

        Assert.Equal(
            "Open <phoneme alphabet=\"ipa\" ph=\"ˈvɛkso\">Vexo &amp; &lt;Grux&gt; \"Zorbic\"</phoneme>",
            ElevenLabsEngine.Text(line));
    }

    /// <summary>
    /// What the with-timestamps endpoint answers for <paramref name="text"/>: a little audio, and every
    /// character timed a tenth of a second after the one before it.
    /// </summary>
    private static string TimedAnswer(string text)
    {
        var characters = text.Select(c => c.ToString()).ToArray();
        var starts = characters.Select((_, i) => i * 0.1).ToArray();

        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["audio_base64"] = Convert.ToBase64String("ID3"u8.ToArray()),
            ["alignment"] = new Dictionary<string, object>
            {
                ["characters"] = characters,
                ["character_start_times_seconds"] = starts,
                ["character_end_times_seconds"] = starts.Select(s => s + 0.1).ToArray(),
            },
        });
    }

    private static ElevenLabsEngine Engine(FakeHttp http)
        => new(FakeHttp.Secrets(new() { ["CUELINE_ELEVENLABS_API_KEY"] = Key }), http.Client, FakeHttp.NoWait());
}

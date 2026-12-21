using System.Net;
using System.Text;
using System.Text.Json;

using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>What the review of the built-in engines found, each held down by a test.</summary>
public sealed class SpeechHardeningTests : IDisposable
{
    /// <summary>What an Azure key looks like: 32 hexadecimal characters.</summary>
    private const string KeyLike = "0123456789abcdef0123456789abcdef";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);

        GC.SuppressFinalize(this);
    }

    private string Out => Path.Combine(folder, "clip.mp3");

    // --- Azure: a key pasted into the region ---------------------------------------------------

    /// <summary>
    /// Why: the Azure key and the region sit one above the other on the same portal page, and
    /// swapping them is the commonest mistake. A key in the region must be refused before anything
    /// is sent — it would become a host name — and the message must not repeat it, or the key ends
    /// up in a CI log.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_key_in_the_region_is_refused_without_being_shown_or_sent()
    {
        var http = new FakeHttp();
        var secrets = FakeHttp.Secrets(new() { ["CUELINE_AZURE_SPEECH_KEY"] = "westeurope", ["CUELINE_AZURE_SPEECH_REGION"] = KeyLike });

        var error = await Assert.ThrowsAsync<RenderException>(
            () => new AzureSpeechEngine(secrets, http.Client, FakeHttp.NoWait())
                .SpeakAsync("Hi.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Out, Ct));

        Assert.DoesNotContain(KeyLike, error.Message);
        Assert.Contains("swapped", error.Message);
        Assert.Empty(http.Requests);
        Assert.True(AzureSpeechEngine.IsRegion("eastus2"));
        Assert.False(AzureSpeechEngine.IsRegion(KeyLike));
    }

    /// <summary>
    /// Why: a connection failure's own message names the host, and an Azure host is built from the
    /// region. Only the service's name and the kind of failure may reach the message.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_connection_failure_does_not_repeat_the_host()
    {
        var host = "secretpart.tts.speech.microsoft.com";
        var http = new FakeHttp();

        for (var i = 0; i < CloudHttp.Attempts; i++)
            http.Fail(new HttpRequestException($"No such host is known. ({host}:443)"));

        var error = await Assert.ThrowsAsync<RenderException>(
            () => Azure(http).SpeakAsync("Hi.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Out, Ct));

        Assert.Contains("Azure Speech could not be reached", error.Message);
        Assert.DoesNotContain(host, error.Message);
        Assert.DoesNotContain("No such host", error.Message);
        Assert.Null(error.InnerException);
    }

    // --- Retrying -------------------------------------------------------------------------------

    /// <summary>
    /// Why: services have bad minutes — 500, 502, 504, a dropped connection — not only rate limits.
    /// Each is waited out and asked again, so one bad minute does not stop a long render.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Server_errors_and_dropped_connections_are_asked_again()
    {
        var waited = new List<TimeSpan>();
        var http = new FakeHttp()
            .Answer(HttpStatusCode.InternalServerError, "{}")
            .Answer(HttpStatusCode.BadGateway, "{}")
            .Fail(new HttpRequestException("connection reset"))
            .Answer(HttpStatusCode.GatewayTimeout, "{}")
            .Audio();

        await new AzureSpeechEngine(AzureSecrets(), http.Client, FakeHttp.NoWait(waited))
            .SpeakAsync("Hi.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Out, Ct);

        Assert.Equal(5, http.Requests.Count);
        Assert.Equal(4, waited.Count);
        Assert.True(waited.Zip(waited.Skip(1)).All(p => p.Second >= p.First));
    }

    /// <summary>
    /// Why: a Retry-After of an hour would hold a render for an hour behind one line of text. Each wait
    /// is capped at two minutes, and all of them together at five; past that the run stops and says so.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Waiting_is_capped_per_wait_and_in_total()
    {
        var waited = new List<TimeSpan>();
        var http = new FakeHttp();

        for (var i = 0; i < CloudHttp.Attempts; i++)
            http.Busy(HttpStatusCode.TooManyRequests, TimeSpan.FromHours(1));

        var error = await Assert.ThrowsAsync<RenderException>(
            () => new AzureSpeechEngine(AzureSecrets(), http.Client, FakeHttp.NoWait(waited))
                .SpeakAsync("Hi.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Out, Ct));

        Assert.All(waited, w => Assert.True(w <= CloudHttp.LongestWait));
        Assert.True(waited.Aggregate(TimeSpan.Zero, (a, b) => a + b) <= CloudHttp.TotalWait);
        Assert.True(http.Requests.Count < CloudHttp.Attempts);
        Assert.Contains("429", error.Message);
    }

    // --- Secrets --------------------------------------------------------------------------------

    /// <summary>
    /// Why: a key from one place and a region from another is a key sent to the wrong region, refused
    /// with no visible reason. Key and region come from the same source, or the message names the
    /// source that is short of one. And stores are read before the environment: a store is chosen on
    /// purpose, an environment variable is often left over from another project.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Key_and_region_come_from_one_source_and_stores_come_first()
    {
        var stores = Path.Combine(folder, "UserSecrets");

        Directory.CreateDirectory(Path.Combine(stores, "cueline"));
        File.WriteAllText(Path.Combine(stores, "cueline", "secrets.json"), """{ "CUELINE_AZURE_SPEECH_KEY": "store-key" }""");

        var environment = new Dictionary<string, string>
        {
            ["CUELINE_AZURE_SPEECH_KEY"] = "env-key",
            ["CUELINE_AZURE_SPEECH_REGION"] = "eastus",
        };
        var secrets = new SpeechSecrets(null, n => environment.GetValueOrDefault(n), stores);

        Assert.Equal("store-key", secrets.Find(Secret.AzureKey));

        var error = Assert.Throws<RenderException>(() => secrets.RequirePair(Secret.AzureKey, Secret.AzureRegion));
        Assert.Contains("user-secrets store 'cueline'", error.Message);
        Assert.Contains("CUELINE_AZURE_SPEECH_REGION", error.Message);
        Assert.DoesNotContain("store-key", error.Message);

        var fromEnvironment = new SpeechSecrets(null, n => environment.GetValueOrDefault(n), Path.Combine(folder, "none"));
        Assert.Equal(("env-key", "eastus"), fromEnvironment.RequirePair(Secret.AzureKey, Secret.AzureRegion));
    }

    // --- Moving from an engine of one's own -----------------------------------------------------

    /// <summary>
    /// Why: projects that read Azure through their own script (Zorbic's Cueline-Lektor.ps1, at -8%)
    /// have hundreds of clips keyed as engine "azure" and the bare voice. Moving to the built-in engine
    /// with "rate": "-8%" would key them with the rate and pay for every one again; "cacheAs" keeps the
    /// old key, and is read from cueline.json.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Cache_as_keeps_the_key_an_engine_of_one_s_own_used()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ProjectConfig.FileName), """
            { "languages": ["pl"],
              "voices": { "pl": { "engine": "azure", "voice": "pl-PL-AgnieszkaNeural", "rate": "-8%", "cacheAs": "pl-PL-AgnieszkaNeural" } } }
            """);

        var voice = ProjectConfig.Load(folder).ForRendering(folder).Voices[Language.Parse("pl")];

        Assert.Equal("-8%", voice.Rate);
        Assert.Equal(
            SpeechKey.For("Otwórz listę.", "azure", "pl-PL-AgnieszkaNeural", "pl"),
            SpeechKey.For("Otwórz listę.", voice.Engine, voice.CacheVoice, "pl"));
    }

    // --- Google ---------------------------------------------------------------------------------

    /// <summary>
    /// Why: Google takes at most 5000 bytes of text a request, counted in UTF-8 — a Polish paragraph is
    /// longer in bytes than it looks. A longer paragraph is split between sentences and the pieces
    /// joined; a single sentence over the limit is refused with a plain message before anything is sent.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Google_text_over_5000_bytes_is_split_between_sentences()
    {
        var sentence = new string('ż', 1000) + ".";              // 2001 bytes
        var paragraph = $"{sentence} {sentence} {sentence}";      // over 6000 bytes
        var piece = Convert.ToBase64String(Encoding.ASCII.GetBytes("AB"));
        var http = new FakeHttp()
            .Answer(HttpStatusCode.OK, $$"""{ "audioContent": "{{piece}}" }""")
            .Answer(HttpStatusCode.OK, $$"""{ "audioContent": "{{piece}}" }""");

        await Google(http).SpeakAsync(paragraph, new VoiceChoice("google", "pl-PL-Wavenet-A"), Language.Parse("pl"), Out, Ct);

        Assert.Equal(2, http.Requests.Count);
        Assert.All(http.Requests, r => Assert.True(
            Encoding.UTF8.GetByteCount(JsonDocument.Parse(r.Body!).RootElement.GetProperty("input").GetProperty("text").GetString()!) <= 5000));
        Assert.Equal("ABAB", File.ReadAllText(Out));

        var tooLong = new FakeHttp();
        var error = await Assert.ThrowsAsync<RenderException>(
            () => Google(tooLong).SpeakAsync(new string('ż', 3000), new VoiceChoice("google", "pl-PL-Wavenet-A"), Language.Parse("pl"), Out, Ct));

        Assert.Contains("5000", error.Message);
        Assert.Empty(tooLong.Requests);
    }

    /// <summary>
    /// Why: Google's 400 has many causes; saying "the voice does not exist" sent people hunting for a
    /// voice that was fine. The message carries Google's own words and only suggests the voice list.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Google_400_carries_google_s_words_instead_of_a_guess()
    {
        var http = new FakeHttp().Answer(HttpStatusCode.BadRequest, """{ "error": { "message": "Invalid speaking rate." } }""");

        var error = await Assert.ThrowsAsync<RenderException>(
            () => Google(http).SpeakAsync("Hi.", new VoiceChoice("google", "en-US-Neural2-F"), Language.Parse("en"), Out, Ct));

        Assert.Contains("Invalid speaking rate.", error.Message);
        Assert.DoesNotContain("Usually the voice", error.Message);
    }

    /// <summary>
    /// Why: a broken service-account key file, or a sign-in answer with no token, must end in a sentence
    /// naming the setting — not in a CryptographicException or KeyNotFoundException reported as a bug
    /// in Cueline — and the key itself is never quoted.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Google_broken_key_file_and_token_answer_are_plain_messages()
    {
        Directory.CreateDirectory(folder);

        var broken = Path.Combine(folder, "broken.json");
        File.WriteAllText(broken, """{ "client_email": "a@b.iam.gserviceaccount.com", "private_key": "-----BEGIN PRIVATE KEY-----\nAAAA\n-----END PRIVATE KEY-----\n" }""");

        var pem = await Assert.ThrowsAsync<RenderException>(
            () => new GoogleSpeechEngine(FakeHttp.Secrets(new() { ["GOOGLE_APPLICATION_CREDENTIALS"] = broken }), new FakeHttp().Client, FakeHttp.NoWait())
                .SpeakAsync("Hi.", new VoiceChoice("google", "en-US-Neural2-F"), Language.Parse("en"), Out, Ct));

        Assert.Contains("GOOGLE_APPLICATION_CREDENTIALS", pem.Message);
        Assert.DoesNotContain("AAAA", pem.Message);

        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var good = Path.Combine(folder, "good.json");
        File.WriteAllText(good, new System.Text.Json.Nodes.JsonObject
        {
            ["client_email"] = "a@b.iam.gserviceaccount.com",
            ["private_key"] = rsa.ExportPkcs8PrivateKeyPem(),
        }.ToJsonString());

        var token = await Assert.ThrowsAsync<RenderException>(
            () => new GoogleSpeechEngine(
                    FakeHttp.Secrets(new() { ["GOOGLE_APPLICATION_CREDENTIALS"] = good }),
                    new FakeHttp().Answer(HttpStatusCode.OK, """{ "token_type": "Bearer" }""").Client,
                    FakeHttp.NoWait())
                .SpeakAsync("Hi.", new VoiceChoice("google", "en-US-Neural2-F"), Language.Parse("en"), Out, Ct));

        Assert.Contains("access token", token.Message);
    }

    /// <summary>
    /// Why: a control character pasted into a story (a backspace, a stray \u0001) cannot be written
    /// into XML at all; left in, building the SSML throws and the render stops. Such characters are
    /// dropped, the rest is said.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Azure_drops_characters_xml_cannot_hold()
    {
        var http = new FakeHttp().Audio();

        await Azure(http).SpeakAsync("Open\u0001 the\u0008 list.", new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Out, Ct);

        Assert.Contains(">Open the list.<", Assert.Single(http.Requests).Body);
    }

    // --- ElevenLabs -----------------------------------------------------------------------------

    /// <summary>
    /// Why: the v2.5 Flash and Turbo models can be told which language to read, which keeps a short
    /// sentence from being read in the wrong accent; the other models refuse language_code with an
    /// error, so they must never be sent one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task ElevenLabs_sends_language_code_only_to_models_that_take_it()
    {
        var http = new FakeHttp().Audio().Audio();
        var engine = ElevenLabs(http);

        await engine.SpeakAsync("Cześć.", new VoiceChoice("elevenlabs", "21m00Tcm4TlvDq8ikWAM") { Model = "eleven_flash_v2_5" }, Language.Parse("pl-PL"), Out, Ct);
        await engine.SpeakAsync("Cześć.", new VoiceChoice("elevenlabs", "21m00Tcm4TlvDq8ikWAM"), Language.Parse("pl"), Out, Ct);

        Assert.Equal("pl", JsonDocument.Parse(http.Requests[0].Body!).RootElement.GetProperty("language_code").GetString());
        Assert.False(JsonDocument.Parse(http.Requests[1].Body!).RootElement.TryGetProperty("language_code", out _));
    }

    /// <summary>
    /// Why: twenty letters and digits look like a voice id but are also a fine voice name. Not found
    /// as an id (404), the value is looked up once by name, and later sentences use the id found.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task ElevenLabs_falls_back_to_a_name_when_an_id_shaped_value_is_not_found()
    {
        const string name = "NarratorForOurFilms1";
        var http = new FakeHttp()
            .Answer(HttpStatusCode.NotFound, """{ "detail": { "message": "voice not found" } }""")
            .Answer(HttpStatusCode.OK, $$"""{ "voices": [ { "voice_id": "realvoiceid000000000", "name": "{{name}}" } ] }""")
            .Audio()
            .Audio();
        var engine = ElevenLabs(http);

        await engine.SpeakAsync("One.", new VoiceChoice("elevenlabs", name), Language.Parse("en"), Out, Ct);
        await engine.SpeakAsync("Two.", new VoiceChoice("elevenlabs", name), Language.Parse("en"), Out, Ct);

        Assert.Equal(4, http.Requests.Count);
        Assert.Contains(name, http.Requests[0].Uri.ToString());
        Assert.Contains("realvoiceid000000000", http.Requests[2].Uri.ToString());
        Assert.Contains("realvoiceid000000000", http.Requests[3].Uri.ToString());
    }

    // --- The command line -----------------------------------------------------------------------

    /// <summary>
    /// Why: "--rate" on a sample read by a program would be dropped and the sample would sound like
    /// a setting that changed nothing. Refused, as the same setting is in cueline.json.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_sample_rate_for_a_program_engine_is_refused()
    {
        var render = new RenderConfig
        {
            Languages = [Language.Parse("en")],
            Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("en")] = new("piper", "en_US-amy-medium") },
        };

        var error = Assert.Throws<RenderException>(() => Voices.Choice(render, Language.Parse("en"), engine: null, voice: null, rate: "-8%"));

        Assert.Contains("--rate", error.Message);
        Assert.Contains("piper", error.Message);
    }

    /// <summary>
    /// Why: a missing cloud key is not a broken machine — every clip may already be cached. doctor
    /// says so as a warning and does not fail because of it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_treats_a_missing_cloud_key_as_a_warning()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ProjectConfig.FileName), """
            { "languages": ["en"], "secretsId": "cueline-tests-no-such-store",
              "voices": { "en": { "engine": "elevenlabs", "voice": "Rachel" } } }
            """);

        using var output = new StringWriter();
        await Doctor.RunAsync(folder, output);

        var line = output.ToString().Split('\n').Single(l => l.StartsWith("elevenlabs", StringComparison.Ordinal));
        Assert.DoesNotContain("MISSING", line);
        Assert.True(line.Contains("key found", StringComparison.Ordinal) || line.Contains("WARNING", StringComparison.Ordinal));
    }

    private static AzureSpeechEngine Azure(FakeHttp http) => new(AzureSecrets(), http.Client, FakeHttp.NoWait());

    private static SpeechSecrets AzureSecrets()
        => FakeHttp.Secrets(new() { ["CUELINE_AZURE_SPEECH_KEY"] = KeyLike, ["CUELINE_AZURE_SPEECH_REGION"] = "westeurope" });

    private static GoogleSpeechEngine Google(FakeHttp http)
        => new(FakeHttp.Secrets(new() { ["CUELINE_GOOGLE_TTS_API_KEY"] = "k" }), http.Client, FakeHttp.NoWait());

    private static ElevenLabsEngine ElevenLabs(FakeHttp http)
        => new(FakeHttp.Secrets(new() { ["CUELINE_ELEVENLABS_API_KEY"] = "k" }), http.Client, FakeHttp.NoWait());
}

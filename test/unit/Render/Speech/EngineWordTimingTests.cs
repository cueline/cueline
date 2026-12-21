using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;

using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// Word timings from the services that can tell: the requests each one takes and the answers each one
/// gives, written by hand from their documentation — no key, no network. The tests at the end really
/// call the services, and are skipped on a machine without keys.
/// </summary>
public sealed class EngineWordTimingTests : IDisposable
{
    private const string AzureKey = "azure-test-key-0000";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    // --- Azure: batch synthesis ------------------------------------------------------------------

    /// <summary>
    /// Why: Azure gives word boundaries over REST only through its batch synthesis API
    /// (https://learn.microsoft.com/azure/ai-services/speech-service/batch-synthesis). Asked for timings,
    /// the paragraph's SSML is sent as a job with wordBoundaryEnabled, asked after until "Succeeded",
    /// its result ZIP is downloaded without the Speech key (the link carries its own signature), the
    /// audio and 0001.word.json are read — the "." boundary is not a word — and the job is deleted.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Azure_says_a_timed_paragraph_through_a_batch_job_and_reads_its_word_boundaries()
    {
        var audio = Encoding.ASCII.GetBytes("ID3-fake-mp3");

        // Shaped as the documentation's own example of a word data file, offsets and durations in ms.
        const string boundaries = """
            [
              { "Text": "The", "AudioOffset": 50, "Duration": 137 },
              { "Text": "rainbow", "AudioOffset": 200, "Duration": 350 },
              { "Text": "has", "AudioOffset": 562, "Duration": 175 },
              { "Text": "seven", "AudioOffset": 750, "Duration": 300 },
              { "Text": "colors", "AudioOffset": 1062, "Duration": 625 },
              { "Text": ".", "AudioOffset": 1700, "Duration": 100 }
            ]
            """;

        var http = new FakeHttp()
            .Answer(HttpStatusCode.Created, """{ "id": "x", "status": "NotStarted" }""")
            .Answer(HttpStatusCode.OK, """{ "id": "x", "status": "Running" }""")
            .Answer(HttpStatusCode.OK, """
                { "id": "x", "status": "Succeeded",
                  "outputs": { "result": "https://stttssvcuse.blob.core.windows.net/batchsynthesis-output/x/results.zip?sv=signature" } }
                """)
            .Answer(HttpStatusCode.OK, Zip(("0001.mp3", audio), ("0001.word.json", Encoding.UTF8.GetBytes(boundaries)), ("summary.json", "{}"u8.ToArray())), "application/zip")
            .Answer(HttpStatusCode.NoContent, []);

        var output = Path.Combine(folder, "clip.mp3");
        var engine = new AzureSpeechEngine(AzureSecrets(), http.Client, FakeHttp.NoWait());

        var result = await ((ISpeechEngine)engine).SpeakAsync(
            new SpeechRequest(SpokenLine.Text("The rainbow has seven colors."), new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), output) { WordTimings = true }, Ct);

        Assert.Equal(5, http.Requests.Count);

        var (create, poll, done, download, delete) = (http.Requests[0], http.Requests[1], http.Requests[2], http.Requests[3], http.Requests[4]);

        Assert.Equal(HttpMethod.Put, create.Method);
        Assert.StartsWith("https://westeurope.api.cognitive.microsoft.com/texttospeech/batchsyntheses/cueline-", create.Uri.ToString(), StringComparison.Ordinal);
        Assert.EndsWith("?api-version=2024-04-01", create.Uri.ToString(), StringComparison.Ordinal);
        Assert.Equal(AzureKey, create.Headers["Ocp-Apim-Subscription-Key"]);

        using var body = JsonDocument.Parse(create.Body!);
        Assert.Equal("SSML", body.RootElement.GetProperty("inputKind").GetString());
        Assert.Contains("The rainbow has seven colors.", body.RootElement.GetProperty("inputs")[0].GetProperty("content").GetString(), StringComparison.Ordinal);
        Assert.True(body.RootElement.GetProperty("properties").GetProperty("wordBoundaryEnabled").GetBoolean());
        Assert.False(body.RootElement.GetProperty("properties").GetProperty("concatenateResult").GetBoolean());
        Assert.Equal(AzureSpeechEngine.OutputFormat, body.RootElement.GetProperty("properties").GetProperty("outputFormat").GetString());

        Assert.Equal(HttpMethod.Get, poll.Method);
        Assert.Equal(create.Uri, poll.Uri);
        Assert.Equal(create.Uri, done.Uri);
        Assert.Equal("stttssvcuse.blob.core.windows.net", download.Uri.Host);
        Assert.False(download.Headers.ContainsKey("Ocp-Apim-Subscription-Key"), "the Speech key went to the result's blob");
        Assert.Equal(HttpMethod.Delete, delete.Method);
        Assert.Equal(create.Uri, delete.Uri);

        Assert.Equal(audio, File.ReadAllBytes(output));
        Assert.Equal(
            [new VoiceWord("The", 50, 187), new VoiceWord("rainbow", 200, 550), new VoiceWord("has", 562, 737), new VoiceWord("seven", 750, 1050), new VoiceWord("colors", 1062, 1687)],
            result.Words);
    }

    /// <summary>
    /// Why: a project that does not ask for timings keeps the quick real-time call it always had —
    /// one request, no batch job, no waiting in a queue.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Azure_without_timings_keeps_the_quick_call()
    {
        var http = new FakeHttp().Audio();
        var engine = new AzureSpeechEngine(AzureSecrets(), http.Client, FakeHttp.NoWait());

        var result = await ((ISpeechEngine)engine).SpeakAsync(
            new SpeechRequest(SpokenLine.Text("Hello."), new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Path.Combine(folder, "x.mp3")), Ct);

        var request = Assert.Single(http.Requests);
        Assert.Equal("https://westeurope.tts.speech.microsoft.com/cognitiveservices/v1", request.Uri.ToString());
        Assert.Null(result.Words);
    }

    /// <summary>
    /// Why: a batch job that fails for a paragraph carrying an element the voice may refuse (a phoneme,
    /// another language) is answered as a refused request, so the narrator says it once more as text —
    /// as it does when the quick call is refused — and the job is still deleted.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Azure_reads_a_failed_batch_job_with_a_risky_element_as_a_refusal()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.Created, """{ "status": "NotStarted" }""")
            .Answer(HttpStatusCode.OK, """{ "status": "Failed" }""")
            .Answer(HttpStatusCode.NoContent, []);

        var line = new SpokenLine([new WordsNode("Open "), new LanguageNode(Language.Parse("en-US"), [new WordsNode("Page Object")])]);
        var engine = new AzureSpeechEngine(AzureSecrets(), http.Client, FakeHttp.NoWait());

        var refused = await Assert.ThrowsAsync<SsmlRejectedException>(() => ((ISpeechEngine)engine).SpeakAsync(
            new SpeechRequest(line, new VoiceChoice("azure", "pl-PL-ZofiaNeural"), Language.Parse("pl"), Path.Combine(folder, "x.mp3")) { WordTimings = true }, Ct));

        Assert.Equal(["lang"], refused.Elements);
        Assert.Equal(HttpMethod.Delete, http.Requests[^1].Method);
    }

    // --- Google: SSML marks through v1beta1 ------------------------------------------------------

    /// <summary>
    /// Why: Google tells when words are said only for SSML marks, through v1beta1 with
    /// enableTimePointing ["SSML_MARK"]
    /// (https://cloud.google.com/text-to-speech/docs/reference/rest/v1beta1/text/synthesize). Asked for
    /// timings, every word gets a mark of its own, the request goes to v1beta1, and each timepoint's
    /// markName and timeSeconds become a word with its start; a word ends where the next begins.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Google_marks_every_word_and_reads_the_timepoints()
    {
        var audio = Encoding.ASCII.GetBytes("ID3-fake-mp3");

        // Shaped as the reference's SynthesizeSpeechResponse: audioContent, timepoints[].markName, timepoints[].timeSeconds.
        var http = new FakeHttp().Answer(HttpStatusCode.OK, $$"""
            {
              "audioContent": "{{Convert.ToBase64String(audio)}}",
              "timepoints": [
                { "markName": "w0", "timeSeconds": 0.05 },
                { "markName": "w1", "timeSeconds": 0.42 },
                { "markName": "w2", "timeSeconds": 0.9 }
              ],
              "audioConfig": { "audioEncoding": "MP3" }
            }
            """);

        var output = Path.Combine(folder, "clip.mp3");
        var engine = new GoogleSpeechEngine(FakeHttp.Secrets(new() { ["CUELINE_GOOGLE_TTS_API_KEY"] = "google-key" }), http.Client, FakeHttp.NoWait());

        var result = await ((ISpeechEngine)engine).SpeakAsync(
            new SpeechRequest(SpokenLine.Text("Otwórz & zapisz."), new VoiceChoice("google", "pl-PL-Wavenet-A"), Language.Parse("pl"), output) { WordTimings = true }, Ct);

        var request = Assert.Single(http.Requests);
        Assert.Equal("https://texttospeech.googleapis.com/v1beta1/text:synthesize", request.Uri.ToString());

        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal(
            """<speak><mark name="w0" />Otwórz <mark name="w1" />&amp; <mark name="w2" />zapisz.</speak>""",
            body.RootElement.GetProperty("input").GetProperty("ssml").GetString());
        Assert.Equal("SSML_MARK", body.RootElement.GetProperty("enableTimePointing")[0].GetString());
        Assert.Equal(audio, File.ReadAllBytes(output));
        Assert.Equal([new VoiceWord("Otwórz", 50, 420), new VoiceWord("&", 420, 900), new VoiceWord("zapisz.", 900, 900)], result.Words);
    }

    /// <summary>
    /// Why: a word said through an element — a brand by its sub alias, a date — gets one mark before
    /// the element and counts as one word, rather than a mark inside an element Google reads whole.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Google_puts_one_mark_before_a_word_said_through_an_element()
    {
        var line = new SpokenLine([new WordsNode("Open "), new AliasNode("Zorbic", "Zorpik"), new WordsNode(" on "), new SayAsNode("date", "dmy", "12.11.2026")]);

        var marked = GoogleSpeechEngine.Marked(line)!;

        Assert.Equal(["Open", "Zorpik", "on", "12.11.2026"], marked.Words);
        Assert.Equal(
            """<speak><mark name="w0" />Open <mark name="w1" /><sub alias="Zorpik">Zorbic</sub> <mark name="w2" />on <mark name="w3" /><say-as interpret-as="date" format="dmy">12.11.2026</say-as></speak>""",
            marked.Ssml);
    }

    /// <summary>
    /// Why: asking for word timings must never cost a film. A Google voice that refuses the marks or
    /// the beta (400) is asked again the ordinary way, and an Azure resource that cannot make batch jobs
    /// (401, 403, 404 to the job) says the paragraph with the quick call; both then have no timings,
    /// and the narrator estimates them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_service_that_refuses_timings_still_says_the_paragraph()
    {
        var google = new FakeHttp()
            .Answer(HttpStatusCode.BadRequest, """{ "error": { "message": "This voice does not support SSML mark." } }""")
            .Answer(HttpStatusCode.OK, $$"""{ "audioContent": "{{Convert.ToBase64String("ID3"u8.ToArray())}}" }""");

        var spoken = await ((ISpeechEngine)new GoogleSpeechEngine(FakeHttp.Secrets(new() { ["CUELINE_GOOGLE_TTS_API_KEY"] = "k" }), google.Client, FakeHttp.NoWait()))
            .SpeakAsync(new SpeechRequest(SpokenLine.Text("Hi."), new VoiceChoice("google", "en-US-Chirp3-HD-Charon"), Language.Parse("en"), Path.Combine(folder, "g.mp3")) { WordTimings = true }, Ct);

        Assert.Equal(["https://texttospeech.googleapis.com/v1beta1/text:synthesize", "https://texttospeech.googleapis.com/v1/text:synthesize"], google.Requests.Select(r => r.Uri.ToString()));
        Assert.Null(spoken.Words);

        var azure = new FakeHttp().Answer(HttpStatusCode.Forbidden, "{}").Audio();

        var said = await ((ISpeechEngine)new AzureSpeechEngine(AzureSecrets(), azure.Client, FakeHttp.NoWait()))
            .SpeakAsync(new SpeechRequest(SpokenLine.Text("Hi."), new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Path.Combine(folder, "a.mp3")) { WordTimings = true }, Ct);

        Assert.Equal("https://westeurope.tts.speech.microsoft.com/cognitiveservices/v1", azure.Requests[^1].Uri.ToString());
        Assert.Empty(said.Words!);
        Assert.True(File.Exists(Path.Combine(folder, "a.mp3")));
    }

    // --- ElevenLabs: with-timestamps -------------------------------------------------------------

    /// <summary>
    /// Why: ElevenLabs' with-timestamps answer times every character
    /// (https://elevenlabs.io/docs/api-reference/text-to-speech/convert-with-timestamps: audio_base64,
    /// alignment.characters, character_start_times_seconds, character_end_times_seconds); characters
    /// are joined into words at spaces, and a break tag Cueline sent is no word.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void ElevenLabs_joins_timed_characters_into_words()
    {
        var text = "Hi <break time=\"0.3s\" /> you";
        var characters = text.Select(c => c.ToString()).ToArray();
        var starts = characters.Select((_, i) => i * 0.1).ToArray();
        var json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["audio_base64"] = Convert.ToBase64String("ID3"u8.ToArray()),
            ["alignment"] = new Dictionary<string, object>
            {
                ["characters"] = characters,
                ["character_start_times_seconds"] = starts,
                ["character_end_times_seconds"] = starts.Select(s => s + 0.1).ToArray(),
            },
        });

        var (_, words) = ElevenLabsEngine.Timed(json, "Rachel");

        Assert.Equal([new VoiceWord("Hi", 0, 200), new VoiceWord("you", 2500, 2800)], words);
    }

    // --- the services themselves -----------------------------------------------------------------

    /// <summary>
    /// Why: the batch job, its polling and its ZIP are only proven by Azure itself. Runs where
    /// CUELINE_AZURE_SPEECH_KEY and CUELINE_AZURE_SPEECH_REGION are set; skipped elsewhere.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Really_times_words_with_azure()
    {
        var (key, region) = (Environment.GetEnvironmentVariable("CUELINE_AZURE_SPEECH_KEY"), Environment.GetEnvironmentVariable("CUELINE_AZURE_SPEECH_REGION"));

        Assert.SkipWhen(string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(region), "No Azure Speech key on this machine.");

        var engine = new AzureSpeechEngine(new SpeechSecrets(null));
        var result = await ((ISpeechEngine)engine).SpeakAsync(
            new SpeechRequest(SpokenLine.Text("The rainbow has seven colors."), new VoiceChoice("azure", "en-US-AvaNeural"), Language.Parse("en"), Path.Combine(folder, "a.mp3")) { WordTimings = true }, Ct);

        Assert.Equal(["The", "rainbow", "has", "seven", "colors"], result.Words!.Select(w => w.Word));
        Assert.True(new FileInfo(Path.Combine(folder, "a.mp3")).Length > 1000);
    }

    /// <summary>
    /// Why: Google's marks are only proven by Google. Runs where CUELINE_GOOGLE_TTS_API_KEY is set.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Really_times_words_with_google()
    {
        Assert.SkipWhen(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CUELINE_GOOGLE_TTS_API_KEY")), "No Google key on this machine.");

        var engine = new GoogleSpeechEngine(new SpeechSecrets(null));
        var result = await ((ISpeechEngine)engine).SpeakAsync(
            new SpeechRequest(SpokenLine.Text("The rainbow has seven colors."), new VoiceChoice("google", "en-US-Neural2-F"), Language.Parse("en"), Path.Combine(folder, "g.mp3")) { WordTimings = true }, Ct);

        Assert.Equal(["The", "rainbow", "has", "seven", "colors."], result.Words!.Select(w => w.Word));
        Assert.True(result.Words!.Zip(result.Words!.Skip(1)).All(p => p.First.StartMs < p.Second.StartMs));
    }

    /// <summary>
    /// Why: ElevenLabs' character timings are only proven by ElevenLabs. Runs where
    /// CUELINE_ELEVENLABS_API_KEY is set.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Really_times_words_with_elevenlabs()
    {
        Assert.SkipWhen(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CUELINE_ELEVENLABS_API_KEY")), "No ElevenLabs key on this machine.");

        var engine = new ElevenLabsEngine(new SpeechSecrets(null));
        var result = await ((ISpeechEngine)engine).SpeakAsync(
            new SpeechRequest(SpokenLine.Text("The rainbow has seven colors."), new VoiceChoice("elevenlabs", "21m00Tcm4TlvDq8ikWAM"), Language.Parse("en"), Path.Combine(folder, "e.mp3")) { WordTimings = true }, Ct);

        Assert.Equal(["The", "rainbow", "has", "seven", "colors."], result.Words!.Select(w => w.Word));
    }

    // --- material --------------------------------------------------------------------------------

    private static SpeechSecrets AzureSecrets()
        => FakeHttp.Secrets(new() { ["CUELINE_AZURE_SPEECH_KEY"] = AzureKey, ["CUELINE_AZURE_SPEECH_REGION"] = "westeurope" });

    private static byte[] Zip(params (string Name, byte[] Bytes)[] files)
    {
        using var memory = new MemoryStream();

        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, bytes) in files)
            {
                using var entry = archive.CreateEntry(name).Open();
                entry.Write(bytes);
            }
        }

        return memory.ToArray();
    }
}

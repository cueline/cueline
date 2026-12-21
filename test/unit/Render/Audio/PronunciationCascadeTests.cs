using System.Text;
using System.Text.Json.Nodes;

using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// One sentence, every engine: what each of them is actually sent for the lexicon's words, and what
/// the brackets inside a cue become. HTTP is a fake — no key is needed and none is used.
/// </summary>
public sealed class PronunciationCascadeTests : IDisposable
{
    private const string Sentence = "Otwórz okno MEPS-A w Zorbicu, a potem wpisz NIP.";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Why: Azure has an SSML element for each of the three words — phonemes for MEPS-A, an alias for
    /// the inflected Zorbicu, spelling for NIP — so it gets them natively, with the written word kept
    /// inside each element.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Azure_gets_phoneme_sub_and_say_as()
    {
        var http = new FakeHttp().Audio();
        var engine = new AzureSpeechEngine(
            FakeHttp.Secrets(new() { ["CUELINE_AZURE_SPEECH_KEY"] = "k", ["CUELINE_AZURE_SPEECH_REGION"] = "westeurope" }), http.Client, FakeHttp.NoWait());
        var voice = new VoiceChoice("azure", "pl-PL-AgnieszkaNeural");

        await engine.SpeakAsync(Request(engine, voice), Ct);

        Assert.Contains(
            "<voice name=\"pl-PL-AgnieszkaNeural\">Otwórz okno <phoneme alphabet=\"ipa\" ph=\"ˈmɛps ˈa\">MEPS-A</phoneme> w " +
            "<sub alias=\"Zorpiku\">Zorbicu</sub>, a potem wpisz <say-as interpret-as=\"characters\">NIP</say-as>.</voice>",
            Assert.Single(http.Requests).Body);
    }

    /// <summary>
    /// Why: Google reads the same three SSML elements, so it gets the same — as SSML input, in a speak
    /// element of its own, instead of the plain text it is sent for a sentence with no lexicon words.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Google_gets_the_same_ssml()
    {
        var http = new FakeHttp().Answer(System.Net.HttpStatusCode.OK, """{ "audioContent": "SUQzLWZha2U=" }""");
        var engine = new GoogleSpeechEngine(FakeHttp.Secrets(new() { ["CUELINE_GOOGLE_TTS_API_KEY"] = "k" }), http.Client, FakeHttp.NoWait());
        var voice = new VoiceChoice("google", "pl-PL-Wavenet-A");

        await engine.SpeakAsync(Request(engine, voice), Ct);

        var input = JsonNode.Parse(Assert.Single(http.Requests).Body!)!["input"]!.AsObject();

        Assert.False(input.ContainsKey("text"));
        Assert.Equal(
            "<speak>Otwórz okno <phoneme alphabet=\"ipa\" ph=\"ˈmɛps ˈa\">MEPS-A</phoneme> w <sub alias=\"Zorpiku\">Zorbicu</sub>, " +
            "a potem wpisz <say-as interpret-as=\"characters\">NIP</say-as>.</speak>",
            input["ssml"]!.GetValue<string>());
    }

    /// <summary>
    /// Why: ElevenLabs' default model takes no phonemes and has no spelling element, so it gets the
    /// text with every word replaced — "say" is the fallback every engine understands.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task ElevenLabs_gets_the_text_replaced()
    {
        var http = new FakeHttp().Audio();
        var engine = new ElevenLabsEngine(FakeHttp.Secrets(new() { ["CUELINE_ELEVENLABS_API_KEY"] = "k" }), http.Client, FakeHttp.NoWait());
        var voice = new VoiceChoice("elevenlabs", "21m00Tcm4TlvDq8ikWAM");

        await engine.SpeakAsync(Request(engine, voice), Ct);

        Assert.Equal(
            "Otwórz okno Meps A w Zorpiku, a potem wpisz N-I-P.",
            JsonNode.Parse(Assert.Single(http.Requests).Body!)!["text"]!.GetValue<string>());
    }

    /// <summary>
    /// Why: the one ElevenLabs model documented to take phoneme tags (eleven_flash_v2) gets MEPS-A as
    /// a phoneme tag inside the text; the rest is still replaced text.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task ElevenLabs_flash_v2_gets_a_phoneme_tag()
    {
        var http = new FakeHttp().Audio();
        var engine = new ElevenLabsEngine(FakeHttp.Secrets(new() { ["CUELINE_ELEVENLABS_API_KEY"] = "k" }), http.Client, FakeHttp.NoWait());
        var voice = new VoiceChoice("elevenlabs", "21m00Tcm4TlvDq8ikWAM") { Model = "eleven_flash_v2" };

        await engine.SpeakAsync(Request(engine, voice), Ct);

        Assert.Equal(
            "Otwórz okno <phoneme alphabet=\"ipa\" ph=\"ˈmɛps ˈa\">MEPS-A</phoneme> w Zorpiku, a potem wpisz N-I-P.",
            JsonNode.Parse(Assert.Single(http.Requests).Body!)!["text"]!.GetValue<string>());
    }

    /// <summary>
    /// Why: Piper — and every engine a project defines as a program — reads plain text and nothing
    /// else, so it gets the text with every word replaced, over standard input as always.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Piper_gets_the_text_replaced()
    {
        var engine = new Recording();

        await ((ISpeechEngine)engine).SpeakAsync(Request(engine, new VoiceChoice("piper", "pl_PL-gosia-medium")), Ct);

        Assert.Equal("Otwórz okno Meps A w Zorpiku, a potem wpisz N-I-P.", Assert.Single(engine.Texts));
    }

    /// <summary>
    /// Why: a foreign phrase ("Page Object" in Polish) can only be switched to English by an engine
    /// that does it — an Azure multilingual voice. A voice that cannot reads it in Polish, and the
    /// render report says so rather than leaving the author to hear it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_a_foreign_phrase_in_its_language_only_where_the_voice_can()
    {
        var azure = new AzureSpeechEngine(FakeHttp.Secrets([]));
        var multilingual = new VoiceChoice("azure", "en-US-AvaMultilingualNeural");
        var polish = new VoiceChoice("azure", "pl-PL-AgnieszkaNeural");
        var warnings = new List<string>();

        var switched = Adapt("Użyj wzorca Page Object.", azure.CapabilitiesFor(multilingual), warnings);
        var kept = Adapt("Użyj wzorca Page Object.", azure.CapabilitiesFor(polish), warnings);

        Assert.Contains("<lang xml:lang=\"en-US\">Page Object</lang>", AzureSpeechEngine.Ssml(switched, multilingual, Language.Parse("pl")));
        Assert.Equal("Użyj wzorca Page Object.", kept.PlainText);
        Assert.True(kept.IsText);
        Assert.Single(warnings);
        Assert.Contains("'Page Object'", warnings[0], StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the brackets a cue may use — a pause, a stressed word, a date, a number, a version, a word
    /// spelled — reach an SSML engine as the elements it has for them, and an engine that has none as
    /// plain text, with a warning for what was given up.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Turns_brackets_into_ssml_or_plain_text()
    {
        const string cue = "Kliknij [[pause:300]] [[em:Zapisz]] do [[date:12.11.2026]], [[number:1200]] razy, w [[version:v0.2.0]] i [[spell:PDF]].";
        var guy = new VoiceChoice("azure", "en-US-GuyNeural");
        var azure = new AzureSpeechEngine(FakeHttp.Secrets([]));
        var warnings = new List<string>();

        var ssml = AzureSpeechEngine.Ssml(Adapt(cue, azure.CapabilitiesFor(guy), warnings), guy, Language.Parse("pl"));
        var text = Adapt(cue, SpeechCapabilities.None, warnings).PlainText;

        Assert.Contains(
            "Kliknij <break time=\"300ms\" /> <emphasis level=\"moderate\">Zapisz</emphasis> do " +
            "<say-as interpret-as=\"date\" format=\"dmy\">12.11.2026</say-as>, <say-as interpret-as=\"cardinal\">1200</say-as> razy, " +
            "w 0 kropka 2 kropka 0 i <say-as interpret-as=\"characters\">PDF</say-as>.",
            ssml);
        Assert.Equal("Kliknij  Zapisz do 12.11.2026, 1200 razy, w 0 kropka 2 kropka 0 i P-D-F.", text);
        Assert.Equal(4, warnings.Count);
    }

    /// <summary>
    /// Why: subtitles, the guide and titles never show a bracket. A bracket that wraps words reads as
    /// the words; a pause, a voice or a style reads as nothing, and takes one space with it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Shows_the_viewer_the_words_and_no_brackets()
    {
        var brand = new Pronunciation(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["app"] = new Dictionary<string, string> { ["default"] = "Zorbic", ["pl"] = "Zorpik" },
        });

        Assert.Equal(
            "Kliknij Zapisz w Zorbic, 12.11.2026, Page Object.",
            brand.Write("[[voice:client]] Kliknij [[pause:300]] [[em:Zapisz]] w [[em:[[app]]]], [[date:dmy|12.11.2026]], [[lang:en-US|Page Object]].[[pause:1s]]"));
        Assert.Equal("Plain text.", brand.Write("Plain text."));
    }

    /// <summary>
    /// Why: a bracket with a colon the narrator does not understand would be read aloud, brackets and
    /// all. It stops the run with the list of what a cue can say.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("Kliknij [[pasue:300]].", "not something the narrator understands")]
    [InlineData("Kliknij [[pause:soon]].", "not a length")]
    [InlineData("Kliknij [[pause:60000]].", "between 1 and")]
    [InlineData("Kliknij [[date:yyyy|2026]].", "not an order")]
    [InlineData("Kliknij [[lang:en-US]].", "the language and the words")]
    [InlineData("[[voice:a]] [[voice:b]] Hej.", "two voices")]
    [InlineData("Kliknij [[em:[[pause:300]]]].", "does not close")]
    [InlineData("Kliknij [[pause:300].", "does not close")]
    [InlineData("Użyj [[lang:english|Page Object]].", "not a language code")]
    public void Refuses_a_bracket_it_cannot_say(string cue, string message)
    {
        var error = Assert.Throws<RenderException>(() => Directives.Read(cue, Language.Parse("pl"), Lexicon.Empty));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: ElevenLabs reads break tags inside the text (not on v3 and v4) and returns, from its
    /// with-timestamps endpoint, when each character is said. Asked for word timings, Cueline calls that
    /// endpoint, writes the audio from its base64 and joins the characters into words; a tag sent inside
    /// the text is not a word.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task ElevenLabs_sends_breaks_and_returns_word_timings_when_asked()
    {
        const string said = "Hej <break time=\"0.3s\" /> ty";
        var characters = said.Select(c => c.ToString()).ToArray();
        var starts = Enumerable.Range(0, characters.Length).Select(i => i * 0.1).ToArray();
        var answer = new JsonObject
        {
            ["audio_base64"] = Convert.ToBase64String(Encoding.ASCII.GetBytes("ID3-fake-mp3")),
            ["alignment"] = new JsonObject
            {
                ["characters"] = new JsonArray([.. characters.Select(c => (JsonNode)c)]),
                ["character_start_times_seconds"] = new JsonArray([.. starts.Select(s => (JsonNode)s)]),
                ["character_end_times_seconds"] = new JsonArray([.. starts.Select(s => (JsonNode)(s + 0.1))]),
            },
        };
        var http = new FakeHttp().Answer(System.Net.HttpStatusCode.OK, answer.ToJsonString());
        var engine = new ElevenLabsEngine(FakeHttp.Secrets(new() { ["CUELINE_ELEVENLABS_API_KEY"] = "k" }), http.Client, FakeHttp.NoWait());
        var voice = new VoiceChoice("elevenlabs", "21m00Tcm4TlvDq8ikWAM");
        var line = SpeechAdapter.Adapt(Directives.Read("Hej [[pause:300]] ty", Language.Parse("pl"), Lexicon.Empty), engine.CapabilitiesFor(voice), Language.Parse("pl"), "elevenlabs");
        var output = Path.Combine(folder, "clip.mp3");

        var result = await engine.SpeakAsync(new SpeechRequest(line, voice, Language.Parse("pl"), output) { WordTimings = true }, Ct);

        var request = Assert.Single(http.Requests);
        Assert.Contains("/with-timestamps?", request.Uri.ToString(), StringComparison.Ordinal);
        Assert.Equal(said, JsonNode.Parse(request.Body!)!["text"]!.GetValue<string>());
        Assert.Equal(["Hej", "ty"], result.Words!.Select(w => w.Word));
        Assert.Equal(0, result.Words![0].StartMs);
        Assert.Equal(300, result.Words![0].EndMs);
        Assert.Equal("ID3-fake-mp3", File.ReadAllText(output));
    }

    /// <summary>
    /// Why: "pause" is not sent to an ElevenLabs model that reads no break tags (v3, v4); it is left out
    /// and the render says so.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_pauses_out_for_elevenlabs_models_without_breaks()
    {
        var engine = new ElevenLabsEngine(FakeHttp.Secrets([]));
        var warnings = new List<string>();

        var line = Adapt("Hej [[pause:300]] ty", engine.CapabilitiesFor(new VoiceChoice("elevenlabs", "x") { Model = "eleven_v3" }), warnings);

        Assert.Equal("Hej  ty", ElevenLabsEngine.Text(line));
        Assert.Single(warnings);
    }

    /// <summary>
    /// Why: taking a bracket out must never glue two words together or leave a double space — on
    /// screen or in what is said. One space goes with it only when there is a space on both sides.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Takes_brackets_out_without_gluing_words()
    {
        Assert.Equal("Kliknij zapisz", Directives.Write("Kliknij [[pause:300]] zapisz"));
        Assert.Equal("Kliknijzapisz", Directives.Write("Kliknij[[pause:300]]zapisz"));
        Assert.Equal("a, b", Directives.Write("a,[[pause:300]] b"));
        Assert.Equal("Koniec.", Directives.Write("Koniec. [[pause:1s]]"));
        Assert.Equal("Hello world", Assert.IsType<PlainPart>(Directives.Read("Hello[[voice:x]] world", Language.Parse("en"), Lexicon.Empty).Parts.Single()).Text);
        Assert.Equal("Hello world", Assert.IsType<PlainPart>(Directives.Read("[[voice:x]] Hello world", Language.Parse("en"), Lexicon.Empty).Parts.Single()).Text);
    }

    /// <summary>
    /// Why: a spelled word is split into letters, not into halves of characters — a letter outside the
    /// basic plane split in two is something no engine can read and XML cannot hold.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Spells_by_letter_and_not_by_half_character()
        => Assert.Equal("A-😀-B", Adapt("[[spell:A😀B]]", SpeechCapabilities.None).PlainText);

    /// <summary>
    /// Why: ElevenLabs documents pauses up to three seconds; a longer one is sent as three, and the
    /// render says so.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Shortens_a_pause_to_what_elevenlabs_makes()
    {
        var warnings = new List<string>();
        var line = Adapt("Hej [[pause:5s]] ty", new ElevenLabsEngine(FakeHttp.Secrets([])).CapabilitiesFor(new VoiceChoice("elevenlabs", "x")), warnings);

        Assert.Equal("Hej <break time=\"3.0s\" /> ty", ElevenLabsEngine.Text(line));
        Assert.Single(warnings);
    }

    private static SpokenLine Adapt(string text, SpeechCapabilities can, List<string>? warnings = null)
        => SpeechAdapter.Adapt(Directives.Read(text, Language.Parse("pl"), LexiconTests.Polish, warnings), can, Language.Parse("pl"), "engine", warnings);

    private SpeechRequest Request(ISpeechEngine engine, VoiceChoice voice)
        => new(Adapt(Sentence, engine.CapabilitiesFor(voice)), voice, Language.Parse("pl"), Path.Combine(folder, $"{Guid.NewGuid():N}.mp3"));

    /// <summary>Keeps what a text-only engine is handed.</summary>
    private sealed class Recording : ISpeechEngine
    {
        public List<string> Texts { get; } = [];

        public string Extension => "wav";

        public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken cancellationToken)
        {
            Texts.Add(text);
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            File.WriteAllText(outputPath, text);

            return Task.CompletedTask;
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);

        GC.SuppressFinalize(this);
    }
}

using System.Net;
using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// The lexicon kept as a pronunciation dictionary on the ElevenLabs account: made once, given a new
/// version only when the lexicon changes, found by name when nothing is remembered, and attached to
/// every request. HTTP is a fake; no key is used.
/// </summary>
public sealed class ElevenLabsDictionaryTests : IDisposable
{
    private const string Voice = "21m00Tcm4TlvDq8ikWAM";

    private readonly string cache = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Why: the first render with a lexicon makes the dictionary — after checking the account has none
    /// of that name — with an alias rule for each "say" and for a spelled word's letters, and attaches
    /// it to the request by id and version.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Makes_the_dictionary_once_and_attaches_it()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [], "has_more": false }""")
            .Answer(HttpStatusCode.OK, """{ "id": "d1", "version_id": "v1", "name": "cueline-my-tutorials-pl" }""")
            .Audio();

        await Speak(http, LexiconTests.Polish);

        Assert.Equal(HttpMethod.Get, http.Requests[0].Method);
        Assert.StartsWith("https://api.elevenlabs.io/v1/pronunciation-dictionaries?", http.Requests[0].Uri.ToString(), StringComparison.Ordinal);
        Assert.Equal("https://api.elevenlabs.io/v1/pronunciation-dictionaries/add-from-rules", http.Requests[1].Uri.ToString());

        var made = JsonNode.Parse(http.Requests[1].Body!)!;
        var rules = made["rules"]!.AsArray().Select(r => (r!["type"]!.GetValue<string>(), r["string_to_replace"]!.GetValue<string>(), r["alias"]?.GetValue<string>())).ToList();

        Assert.Equal("cueline-my-tutorials-pl", made["name"]!.GetValue<string>());
        Assert.Contains(("alias", "Zorbic", "Zorpik"), rules);
        Assert.Contains(("alias", "MEPS-A", "Meps A"), rules);
        Assert.Contains(("alias", "NIP", "N-I-P"), rules);
        Assert.DoesNotContain(rules, r => r.Item2 == "Page Object");

        Assert.Equal(Locator("d1", "v1"), Locator(http.Requests[2]));
    }

    /// <summary>
    /// Why: a render with the same lexicon must not add a version to the account. What was sent is
    /// remembered in the project's cache, so the next run — a new process — only attaches it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Adds_no_version_while_the_lexicon_is_the_same()
    {
        var first = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [] }""")
            .Answer(HttpStatusCode.OK, """{ "id": "d1", "version_id": "v1" }""")
            .Audio();
        var second = new FakeHttp().Audio().Audio();

        await Speak(first, LexiconTests.Polish);
        await Speak(second, LexiconTests.Polish, "Drugie zdanie.", "Trzecie zdanie.");

        Assert.Equal(2, second.Requests.Count);
        Assert.All(second.Requests, r => Assert.Contains("/v1/text-to-speech/", r.Uri.ToString(), StringComparison.Ordinal));
        Assert.All(second.Requests, r => Assert.Equal(Locator("d1", "v1"), Locator(r)));
    }

    /// <summary>
    /// Why: a changed lexicon is one new version of the same dictionary (set-rules), not a new
    /// dictionary, and the requests after it use that version.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Makes_a_new_version_when_the_lexicon_changes()
    {
        var first = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [] }""")
            .Answer(HttpStatusCode.OK, """{ "id": "d1", "version_id": "v1" }""")
            .Audio();
        var changed = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "id": "d1", "version_id": "v2", "version_rules_num": 1 }""")
            .Audio();

        await Speak(first, LexiconTests.Polish);
        await Speak(changed, Words(("Zorbic", "Zorbik")));

        Assert.Equal("https://api.elevenlabs.io/v1/pronunciation-dictionaries/d1/set-rules", changed.Requests[0].Uri.ToString());
        Assert.Single(JsonNode.Parse(changed.Requests[0].Body!)!["rules"]!.AsArray());
        Assert.Equal(Locator("d1", "v2"), Locator(changed.Requests[1]));
    }

    /// <summary>
    /// Why: with nothing remembered — a new machine, a cleared cache — the dictionary of that name on
    /// the account is brought up to date, not made a second time.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Finds_the_dictionary_by_name_when_nothing_is_remembered()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [ { "id": "other", "name": "someone-else" } ], "has_more": true, "next_cursor": "c2" }""")
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [ { "id": "d9", "name": "cueline-my-tutorials-pl", "latest_version_id": "old" } ], "has_more": false }""")
            .Answer(HttpStatusCode.OK, """{ "id": "d9", "version_id": "v7" }""")
            .Audio();

        await Speak(http, LexiconTests.Polish);

        Assert.Contains("cursor=c2", http.Requests[1].Uri.ToString(), StringComparison.Ordinal);
        Assert.Equal("https://api.elevenlabs.io/v1/pronunciation-dictionaries/d9/set-rules", http.Requests[2].Uri.ToString());
        Assert.Equal(Locator("d9", "v7"), Locator(http.Requests[3]));
    }

    /// <summary>
    /// Why: phoneme rules go only into the dictionary of the model that reads phonemes, under a name of
    /// its own, so one dictionary never serves models that would read it differently.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Puts_phoneme_rules_only_in_the_phoneme_dictionary()
    {
        var dictionaries = new ElevenLabsDictionaries(Words(("Kraków", null, "ˈkrakuf")), "My Tutorials", cache);

        Assert.Empty(dictionaries.Rules(Language.Parse("pl"), phonemes: false));
        Assert.Equal("phoneme", dictionaries.Rules(Language.Parse("pl"), phonemes: true).Single()!["type"]!.GetValue<string>());
        Assert.Equal("cueline-my-tutorials-pl-phonemes", dictionaries.NameFor(Language.Parse("pl"), phonemes: true));
    }

    /// <summary>
    /// Why: the dictionary does not touch the cache key — the key is the text Cueline already replaced —
    /// and a project without a lexicon (or with it turned off) sends exactly the request it always sent.
    /// It is on by default in a project, and off in cueline.json with "elevenlabs": { "dictionary": false }.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Changes_no_key_and_nothing_for_a_project_without_a_lexicon()
    {
        var on = new RenderConfig { Lexicon = LexiconTests.Polish, ElevenLabsDictionary = true, CacheFolder = cache };
        var off = on with { ElevenLabsDictionary = false };
        var voice = new VoiceChoice("elevenlabs", Voice);
        var warnings = new List<string>();

        var keyOn = Speaking.Prepare(on, "Otwórz Zorbicu.", Language.Parse("pl"), voice, CloudEngines.For(on), warnings).Line.Canonical;
        var keyOff = Speaking.Prepare(off, "Otwórz Zorbicu.", Language.Parse("pl"), voice, CloudEngines.For(off), warnings).Line.Canonical;

        Assert.Equal(keyOff, keyOn);
        Assert.NotNull(CloudEngines.Dictionaries(on, null));
        Assert.Null(CloudEngines.Dictionaries(off, null));
        Assert.Null(CloudEngines.Dictionaries(on with { Lexicon = Lexicon.Empty }, null));

        var http = new FakeHttp().Audio();
        await SpeakIn(http, LexiconTests.Polish, "de", "Hallo.");

        Assert.False(JsonNode.Parse(Assert.Single(http.Requests).Body!)!.AsObject().ContainsKey("pronunciation_dictionary_locators"));

        Assert.True(new ProjectConfig().ElevenLabs.Dictionary);
        Assert.True(new ProjectConfig().ForRendering(cache).ElevenLabsDictionary);
    }

    /// <summary>
    /// Why: every add-from-rules that gets through makes one more dictionary. A 500 may come after the
    /// dictionary was made, so the account is searched before making it again, and a dictionary found
    /// there is brought up to date instead of made a second time.
    /// </summary>
    [Fact]
    public async Task Looks_for_the_dictionary_before_making_it_again_after_a_server_error()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [], "has_more": false }""")
            .Answer(HttpStatusCode.InternalServerError, "{}")
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [ { "id": "d1", "name": "cueline-my-tutorials-pl" } ], "has_more": false }""")
            .Answer(HttpStatusCode.OK, """{ "id": "d1", "version_id": "v2" }""")
            .Audio();

        await Speak(http, LexiconTests.Polish);

        Assert.Single(http.Requests, r => r.Uri.AbsolutePath.EndsWith("/add-from-rules", StringComparison.Ordinal));
        Assert.Equal("https://api.elevenlabs.io/v1/pronunciation-dictionaries/d1/set-rules", http.Requests[3].Uri.ToString());
        Assert.Equal(Locator("d1", "v2"), Locator(http.Requests[4]));
    }

    /// <summary>Why: when the search shows the failed attempt made nothing, the dictionary is made again.</summary>
    [Fact]
    public async Task Makes_the_dictionary_again_when_the_failed_attempt_made_nothing()
    {
        var http = new FakeHttp()
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [], "has_more": false }""")
            .Fail(new HttpRequestException(HttpRequestError.ResponseEnded, "connection reset"))
            .Answer(HttpStatusCode.OK, """{ "pronunciation_dictionaries": [], "has_more": false }""")
            .Answer(HttpStatusCode.OK, """{ "id": "d1", "version_id": "v1" }""")
            .Audio();

        await Speak(http, LexiconTests.Polish);

        Assert.Equal(2, http.Requests.Count(r => r.Uri.AbsolutePath.EndsWith("/add-from-rules", StringComparison.Ordinal)));
        Assert.Equal(Locator("d1", "v1"), Locator(http.Requests[4]));
    }

    /// <summary>
    /// Why: two headwords that differ only in case (Vexo, vexo) were two rules finding any case, and the
    /// service chose which one said VEXO. Each now matches only as written, as the render prefers; a word
    /// with no such twin still matches any case.
    /// </summary>
    [Fact]
    public void Two_headwords_differing_only_in_case_each_match_as_written()
    {
        var rules = new ElevenLabsDictionaries(Words(("Vexo", "Weksa"), ("vexo", "weksa"), ("Grux", "Gruks")), "My Tutorials", cache)
            .Rules(Language.Parse("pl"), phonemes: false)
            .ToDictionary(r => r!["string_to_replace"]!.GetValue<string>(), r => r!["case_sensitive"]?.GetValue<bool>());

        Assert.Equal(3, rules.Count);
        Assert.Null(rules["Vexo"]);
        Assert.Null(rules["vexo"]);
        Assert.False(rules["Grux"]);
    }

    private async Task Speak(FakeHttp http, Lexicon lexicon, params string[] cues)
        => await SpeakIn(http, lexicon, "pl", cues);

    private async Task SpeakIn(FakeHttp http, Lexicon lexicon, string language, params string[] cues)
    {
        var dictionaries = new ElevenLabsDictionaries(lexicon, "My Tutorials", cache, http.Client, FakeHttp.NoWait());
        var engine = new ElevenLabsEngine(FakeHttp.Secrets(new() { ["CUELINE_ELEVENLABS_API_KEY"] = "k" }), http.Client, FakeHttp.NoWait(), dictionaries);
        var voice = new VoiceChoice("elevenlabs", Voice);

        foreach (var cue in cues.Length == 0 ? ["Otwórz Zorbicu."] : cues)
        {
            var line = SpeechAdapter.Adapt(Directives.Read(cue, Language.Parse(language), lexicon), engine.CapabilitiesFor(voice), Language.Parse(language), "elevenlabs");

            await engine.SpeakAsync(new SpeechRequest(line, voice, Language.Parse(language), Path.Combine(cache, $"{Guid.NewGuid():N}.mp3")), Ct);
        }
    }

    private static (string?, string?) Locator(FakeHttp.Seen request)
    {
        var locator = JsonNode.Parse(request.Body!)!["pronunciation_dictionary_locators"]!.AsArray().Single()!;

        return (locator["pronunciation_dictionary_id"]!.GetValue<string>(), locator["version_id"]!.GetValue<string>());
    }

    private static (string?, string?) Locator(string id, string version) => (id, version);

    private static Lexicon Words(params (string Written, string Say)[] words)
        => Words([.. words.Select(w => (w.Written, (string?)w.Say, (string?)null))]);

    private static Lexicon Words(params (string Written, string? Say, string? Ipa)[] words)
        => new(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = words.ToDictionary(w => w.Written, w => new LexiconEntry { Say = w.Say, Ipa = w.Ipa }),
        });

    public void Dispose()
    {
        if (Directory.Exists(cache))
            Directory.Delete(cache, recursive: true);

        GC.SuppressFinalize(this);
    }
}

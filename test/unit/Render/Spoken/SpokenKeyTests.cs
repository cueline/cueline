using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// The speech cache keys what is said, not what is written and not how it is sent — and a sentence
/// the lexicon does not touch keeps, byte for byte, the key it had before the lexicon existed. These
/// are the conditions for introducing the lexicon at all: no clip already paid for may be
/// said again because of it.
/// </summary>
public sealed class SpokenKeyTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Why: the key of a sentence with no lexicon word is frozen here as a literal — the SHA-256 of the
    /// text, then the engine, the voice and the language — exactly as SpeechKey made it before this
    /// change. Any drift would quietly re-say every clip of every project.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_unchanged_sentence_keeps_the_key_it_had_before_the_lexicon()
    {
        var narrator = Narrator(Lexicon(("Zorbic", "Zorpik")));

        var (line, voice, _) = narrator.Prepare("Open the customer list.", Language.Parse("en"), Voice, []);

        Assert.Equal(
            "cc5f270d1755c8a9b8d198fab0d81d6684c87f9929136698405ae387012ecaff-piper-en_us-amy-medium-en",
            SpeechKey.For(line.Canonical, voice.Engine, voice.CacheVoice, "en"));
        Assert.Equal("Open the customer list.", line.Canonical);
    }

    /// <summary>
    /// Why: a project that already has its clips adds a lexicon, and the sentences that use none of its
    /// words are found in the cache — not one of them is said again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Clips_made_before_the_lexicon_are_found_after_it()
    {
        var engine = new Counting();

        await Narrator(Lexicon(), engine).SpeakAsync(Steps("Open the customer list.", "Click Save."), Out("before"), Ct);
        var after = await Narrator(Lexicon(("Zorbic", "Zorpik"), ("MEPS", "Meps")), engine)
            .SpeakAsync(Steps("Open the customer list.", "Click Save."), Out("after"), Ct);

        Assert.Equal(2, engine.Spoken);
        Assert.Equal(0, after.Spoken);
        Assert.Equal(2, after.Cached);
    }

    /// <summary>
    /// Why: changing an entry no sentence uses changes no key, so nothing is said again.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Changing_an_unrelated_entry_changes_no_key()
    {
        var engine = new Counting();
        var steps = Steps("Open Zorbic.", "Click Save.");

        await Narrator(Lexicon(("Zorbic", "Zorpik"), ("MEPS", "Meps")), engine).SpeakAsync(steps, Out("1"), Ct);
        var second = await Narrator(Lexicon(("Zorbic", "Zorpik"), ("MEPS", "Mepsy"), ("NIP", "nip")), engine).SpeakAsync(steps, Out("2"), Ct);

        Assert.Equal(0, second.Spoken);
    }

    /// <summary>
    /// Why: changing an entry a sentence uses re-says that sentence and only that one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Changing_a_used_entry_changes_only_that_sentences_key()
    {
        var engine = new Counting();
        var steps = Steps("Open Zorbic.", "Click Save.");

        await Narrator(Lexicon(("Zorbic", "Zorpik")), engine).SpeakAsync(steps, Out("1"), Ct);
        var second = await Narrator(Lexicon(("Zorbic", "Zorbik")), engine).SpeakAsync(steps, Out("2"), Ct);

        Assert.Equal(1, second.Spoken);
        Assert.Equal(1, second.Cached);
        Assert.Equal("Open Zorbik.", engine.Texts[^1]);
    }

    /// <summary>
    /// Why: the key does not depend on how a word travels. The same word said through an SSML alias
    /// and substituted into the text is the same clip — so a later change in how an engine is sent the
    /// lexicon (text today, &lt;sub&gt; tomorrow, or the other way round) re-says nothing. And the
    /// substituted sentence keys exactly like the same words written out by hand.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_key_is_the_same_whichever_way_a_word_is_sent()
    {
        var utterance = Directives.Read("Otwórz Zorbicu.", Language.Parse("pl"), Lexicon(("Zorbic", "Zorpik")));

        var asText = SpeechAdapter.Adapt(utterance, SpeechCapabilities.None, Language.Parse("pl"), "x");
        var asSub = SpeechAdapter.Adapt(utterance, new SpeechCapabilities(Alias: true), Language.Parse("pl"), "x");

        Assert.IsType<AliasNode>(asSub.Nodes[1]);
        Assert.Equal(asText.Canonical, asSub.Canonical);
        Assert.Equal("Otwórz Zorpiku.", asSub.Canonical);
        Assert.Equal(SpeechKey.For("Otwórz Zorpiku.", "azure", "v", "pl"), SpeechKey.For(asSub.Canonical, "azure", "v", "pl"));
    }

    /// <summary>
    /// Why: phonemes, spelling and another language are not the same as their substituted text, so
    /// the key says which was used — and an engine that cannot use them is keyed by what it actually
    /// says, so changing an entry's phonemes does not re-say Piper's clips.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Phonemes_change_only_the_keys_of_engines_that_say_them()
    {
        static string Canonical(string ipa, SpeechCapabilities can)
            => SpeechAdapter.Adapt(
                Directives.Read("Okno MEPS-A.", Language.Parse("pl"), new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
                {
                    ["pl"] = new Dictionary<string, LexiconEntry> { ["MEPS-A"] = new() { Say = "Meps A", Ipa = ipa } },
                })),
                can, Language.Parse("pl"), "x").Canonical;

        var ssml = new SpeechCapabilities(Alias: true, Phonemes: true);

        Assert.NotEqual(Canonical("ˈmɛps ˈa", ssml), Canonical("ˈmɛps a", ssml));
        Assert.Equal(Canonical("ˈmɛps ˈa", SpeechCapabilities.None), Canonical("ˈmɛps a", SpeechCapabilities.None));
        Assert.Equal("Okno Meps A.", Canonical("ˈmɛps ˈa", SpeechCapabilities.None));
    }

    /// <summary>
    /// Why: "cacheAs" lets a project move to a built-in engine without paying for its clips again. It
    /// has to keep working for every sentence the lexicon leaves alone.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Cache_as_still_names_the_voice_in_the_key()
    {
        var voice = new VoiceChoice("azure", "pl-PL-AgnieszkaNeural") { Rate = "-8%", CacheAs = "pl-PL-AgnieszkaNeural" };
        var narrator = Narrator(Lexicon(("Zorbic", "Zorpik")), voices: new() { [Language.Parse("en")] = voice });

        var (line, chosen, _) = narrator.Prepare("Click Save.", Language.Parse("en"), voice, []);

        Assert.Equal(
            "7872e76a8c07f325e25c4fc509adc25781f32f79e59fb833cee2bf48382d71d6-azure-pl-pl-agnieszkaneural-en",
            SpeechKey.For(line.Canonical, chosen.Engine, chosen.CacheVoice, "en"));
    }

    /// <summary>
    /// Why: naming a voice or a style for a paragraph changes who says it, never the words — the key
    /// of "[[voice:client]] Click Save." is the key "Click Save." has in the client's voice.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_voice_bracket_changes_the_voice_and_not_the_words()
    {
        var client = new VoiceChoice("piper", "en_US-joe-medium");
        var narrator = Narrator(Lexicon(), cast: new() { ["client"] = new Dictionary<Language, VoiceChoice> { [Language.Parse("en")] = client } });

        var (line, chosen, _) = narrator.Prepare("[[voice:client]] Click Save.", Language.Parse("en"), Voice, []);

        Assert.Equal(client, chosen);
        Assert.Equal(
            SpeechKey.For("Click Save.", "piper", "en_US-joe-medium", "en"),
            SpeechKey.For(line.Canonical, chosen.Engine, chosen.CacheVoice, "en"));
    }

    /// <summary>
    /// Why: a paragraph in another style sounds different, so it is a different clip — also for a
    /// voice that keeps its old clips through "cacheAs", which would otherwise hand back the plain one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_style_bracket_is_another_clip_even_under_cache_as()
    {
        var voice = new VoiceChoice("azure", "pl-PL-AgnieszkaNeural") { CacheAs = "old" };
        var narrator = Narrator(Lexicon(), voices: new() { [Language.Parse("en")] = voice });

        var (plain, plainVoice, _) = narrator.Prepare("Click Save.", Language.Parse("en"), voice, []);
        var (styled, styledVoice, _) = narrator.Prepare("[[style:cheerful]] Click Save.", Language.Parse("en"), voice, []);

        Assert.Equal("cheerful", styledVoice.Style);
        Assert.Equal(plain.Canonical, styled.Canonical);
        Assert.NotEqual(
            SpeechKey.For(plain.Canonical, plainVoice.Engine, plainVoice.CacheVoice, "en"),
            SpeechKey.For(styled.Canonical, styledVoice.Engine, styledVoice.CacheVoice, "en"));
    }

    // --- material ------------------------------------------------------------------------------

    private static readonly VoiceChoice Voice = new("piper", "en_US-amy-medium");

    private static Lexicon Lexicon(params (string Written, string Say)[] words)
        => new(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["en"] = words.ToDictionary(w => w.Written, w => new LexiconEntry { Say = w.Say }),
            ["pl"] = words.ToDictionary(w => w.Written, w => new LexiconEntry { Say = w.Say }),
        });

    private Narrator Narrator(
        Lexicon lexicon,
        ISpeechEngine? engine = null,
        Dictionary<Language, VoiceChoice>? voices = null,
        Dictionary<string, IReadOnlyDictionary<Language, VoiceChoice>>? cast = null)
        => new(
            new RenderConfig
            {
                Languages = [Language.Parse("en")],
                Voices = voices ?? new Dictionary<Language, VoiceChoice> { [Language.Parse("en")] = Voice },
                Cast = cast ?? new Dictionary<string, IReadOnlyDictionary<Language, VoiceChoice>>(),
                Lexicon = lexicon,
                CacheDirectory = Path.Combine(folder, "cache"),
            },
            engines: _ => engine ?? new Counting(),
            probe: new Fixed(),
            cache: new SpeechCache(Path.Combine(folder, "cache")));

    private string Out(string name) => Path.Combine(folder, name);

    private static StepsDocument Steps(params string[] cues) => new(
        Json.FormatVersion,
        "keys",
        0,
        0,
        false,
        ["en"],
        new Dictionary<string, string> { ["en"] = "Keys" },
        [.. cues.Select((cue, i) => new StepEntry(i + 1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, [cue]) }))]);

    private sealed class Counting : ISpeechEngine
    {
        public int Spoken => Texts.Count;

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

    private sealed class Fixed : IDurationProbe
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

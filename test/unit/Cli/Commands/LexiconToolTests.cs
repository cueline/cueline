using System.Xml.Linq;

using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// The author's tools for the lexicon — hearing a sentence, seeing what the narrator is sent, finding
/// words that will sound wrong — and what a render reports and keeps beside its clips.
/// </summary>
public sealed class LexiconToolTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Why: "cueline lexicon show" exists so an author sees exactly what the narrator gets — the SSML
    /// for Azure, the text for Piper — and what the screen shows, without paying for a sentence. It
    /// makes no request: nothing is said and no key is needed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Show_prints_what_each_engine_is_sent_and_what_the_screen_shows()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural"));
        using var azure = new StringWriter();
        using var piper = new StringWriter();

        LexiconTool.Show(render, "Otwórz okno MEPS-A w Zorbicu, a potem wpisz NIP.", Language.Parse("pl"), null, null, azure);
        LexiconTool.Show(render, "Otwórz okno MEPS-A w Zorbicu, a potem wpisz NIP.", Language.Parse("pl"), "piper", "pl_PL-gosia-medium", piper);

        Assert.Contains("screen     Otwórz okno MEPS-A w Zorbicu, a potem wpisz NIP.", azure.ToString());
        Assert.Contains("<sub alias=\"Zorpiku\">Zorbicu</sub>", azure.ToString());
        Assert.Contains("sent       Otwórz okno Meps A w Zorpiku, a potem wpisz N-I-P.", piper.ToString());
        Assert.Contains("cache key  ", piper.ToString());
    }

    /// <summary>
    /// Why: a project that moved to a built-in engine keeps the clips it paid for through "cacheAs".
    /// "cueline lexicon show" printed the key without it, so every sentence looked as if it would be
    /// said and paid for again, while the render found them all. The key shown is the key a render
    /// uses; a voice or rate named on the command line is another clip and is keyed as one.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Show_prints_the_cache_key_a_render_uses_cacheAs_included()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural") { Rate = "-8%", CacheAs = "pl-PL-AgnieszkaNeural" });
        using var configured = new StringWriter();

        LexiconTool.Show(render, "Otwórz okno.", Language.Parse("pl"), null, null, configured);

        var key = configured.ToString().Split(Environment.NewLine).Single(l => l.StartsWith("cache key", StringComparison.Ordinal));
        Assert.EndsWith("-azure-pl-pl-agnieszkaneural-pl", key, StringComparison.Ordinal);
        Assert.DoesNotContain("rate", key, StringComparison.Ordinal);

        var other = Voices.Choice(render, Language.Parse("pl"), null, "pl-PL-MarekNeural", rate: null);
        Assert.Null(other.CacheAs);
        Assert.Null(Voices.Choice(render, Language.Parse("pl"), null, null, rate: "+5%").CacheAs);
    }

    /// <summary>
    /// Why: with one shared pronunciation file under every project, a word said wrongly has to be fixed
    /// where it is written. "cueline lexicon show" names that file for each headword the sentence has,
    /// in the sentence's language only.
    /// </summary>
    [Fact]
    public void Show_names_the_file_each_headword_of_the_sentence_comes_from()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural"));
        var origins = new Dictionary<(string Language, string Word), string>
        {
            [("pl", "Zorbic")] = @"C:\shared\lexicon.json",
            [("pl", "NIP")] = "cueline.json",
            [("pl", "Vexo")] = @"C:\shared\lexicon.json",
            [("en", "NIP")] = @"C:\shared\en.json",
        };
        using var output = new StringWriter();

        LexiconTool.Show(render, "Otwórz Zorbicu i wpisz NIP.", Language.Parse("pl"), null, null, output, origins);

        var text = output.ToString();
        Assert.Contains(@"lexicon    Zorbic · C:\shared\lexicon.json", text);
        Assert.Contains("lexicon    NIP · cueline.json", text);
        Assert.DoesNotContain("lexicon    Vexo", text);
        Assert.DoesNotContain("en.json", text);
    }

    /// <summary>
    /// Why: "cueline lexicon show" names only the headwords the render would find, by the lexicon's own
    /// rules: a spelled word is not named for the same letters in small type, nor a headword inside
    /// another word.
    /// </summary>
    [Fact]
    public void Show_names_only_the_headwords_the_render_finds()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural"));
        var origins = new Dictionary<(string Language, string Word), string>
        {
            [("pl", "NIP")] = "cueline.json",
            [("pl", "MEPS")] = "cueline.json",
            [("pl", "Zorbic")] = "cueline.json",
        };
        using var output = new StringWriter();

        LexiconTool.Show(render, "Wpisz nip w XMEPS i otwórz ZORBICU.", Language.Parse("pl"), null, null, output, origins);

        var text = output.ToString();
        Assert.DoesNotContain("lexicon    NIP", text);
        Assert.DoesNotContain("lexicon    MEPS", text);
        Assert.Contains("lexicon    Zorbic · cueline.json", text);
    }

    /// <summary>
    /// Why: "cueline lexicon show" names what the render reads. A sentence in "pl-PL" is said with the
    /// "pl" words when the lexicon has none of its own, so it names those; a word inside [[lang:...]] is
    /// not looked up, so it is not named.
    /// </summary>
    [Fact]
    public void Show_names_the_headwords_a_regional_language_reads_and_none_inside_a_bracket()
    {
        var render = Render(new VoiceChoice("piper", "pl_PL-gosia-medium"));
        var origins = new Dictionary<(string Language, string Word), string>
        {
            [("pl", "Zorbic")] = "cueline.json",
            [("pl", "MEPS")] = "cueline.json",
        };
        using var output = new StringWriter();

        LexiconTool.Show(render, "Otwórz Zorbicu i [[lang:en-US|MEPS]].", Language.Parse("pl-PL"), "piper", "pl_PL-gosia-medium", output, origins);

        var text = output.ToString();
        Assert.Contains("lexicon    Zorbic · cueline.json", text);
        Assert.DoesNotContain("lexicon    MEPS", text);
    }

    /// <summary>
    /// Why: "cueline lexicon check" lists the words most likely to sound wrong — acronyms, digits
    /// inside words, capitals in the middle — that the lexicon does not cover yet, most frequent first,
    /// with the stories they are in. Words the lexicon already covers are not listed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Check_lists_the_words_the_lexicon_does_not_cover()
    {
        using var output = new StringWriter();

        LexiconTool.Check(
            Render(new VoiceChoice("piper", "pl")),
            [
                ("first", "pl", "Wpisz NIP i REGON w Zorbicu."),
                ("second", "pl", "Kliknij REGON, potem PayPal i v2."),
                ("second", "pl", "Zwykłe zdanie bez niczego."),
            ],
            output);

        var lines = output.ToString().Split(Environment.NewLine);

        Assert.StartsWith("pl   REGON", lines[0], StringComparison.Ordinal);
        Assert.Contains("2×  first, second", lines[0], StringComparison.Ordinal);
        Assert.Contains(lines, l => l.Contains("PayPal", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains(" v2 ", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains(" NIP ", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains("Zorbic", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: Azure and ElevenLabs read a PLS lexicon in their own tools; Cueline writes one from the same
    /// file rather than anyone keeping two dictionaries. An alias for "say", a spelled word as its
    /// letters, and a foreign phrase left out with a word about why.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Pls_writes_the_lexicon_as_a_pronunciation_lexicon()
    {
        var pls = LexiconTool.Pls(LexiconTests.Polish, Language.Parse("pl"), out var skipped);

        XNamespace ns = "http://www.w3.org/2005/01/pronunciation-lexicon";
        var lexicon = XDocument.Parse(pls).Root!;
        var aliases = lexicon.Elements(ns + "lexeme").ToDictionary(l => l.Element(ns + "grapheme")!.Value, l => l.Element(ns + "alias")?.Value);

        Assert.Equal("pl", lexicon.Attribute(XNamespace.Xml + "lang")!.Value);
        Assert.Equal("Zorpik", aliases["Zorbic"]);
        Assert.Equal("Meps A", aliases["MEPS-A"]);
        Assert.Equal("N I P", aliases["NIP"]);
        Assert.False(aliases.ContainsKey("Page Object"));
        Assert.Contains(skipped, s => s.Contains("Page Object", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: "cueline voices --sample pl --text ..." says the author's own sentence through the lexicon,
    /// exactly as a film would — so an entry can be heard before a film is made with it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_sample_says_the_given_text_through_the_lexicon()
    {
        var render = Render(new VoiceChoice("piper", "pl_PL-gosia-medium"));
        var engine = new Writing();

        await Voices.SampleAsync(render, render.Voices[Language.Parse("pl")], Language.Parse("pl"), Path.Combine(root, "samples"), _ => engine, text: "Otwórz Zorbic.");

        Assert.Equal("Otwórz Zorpik.", engine.LastText);
    }

    /// <summary>
    /// Why: what the voice could not do — a foreign word read in the sentence's language, a pause a
    /// model cannot make — is in the render's report, once per kind, instead of being found by
    /// listening to the film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_render_reports_what_the_voice_could_not_do()
    {
        var render = Render(new VoiceChoice("piper", "pl")) with { CacheDirectory = Path.Combine(root, "cache") };
        var steps = Steps("Użyj Page Object.", "Znowu Page Object [[pause:300]] tutaj.");

        var result = await new Narrator(render, _ => new Writing(), new Second(), new SpeechCache(Path.Combine(root, "cache")))
            .SpeakAsync(steps, Path.Combine(root, "out"), Ct);

        Assert.Equal(2, result.Warnings.Count);
        Assert.Contains(result.Warnings, w => w.Contains("'Page Object'", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, w => w.Contains("[[pause:300]]", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: word timings are kept beside the clip in the cache and written into voice.json, so a clip
    /// found in the cache keeps them — and a clip made before timings were asked for is used as it is,
    /// never said again to get them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Word_timings_are_kept_with_the_clip_and_never_cost_a_new_clip()
    {
        var cache = new SpeechCache(Path.Combine(root, "cache"));
        var timed = new Timed();
        var plain = Render(new VoiceChoice("piper", "pl")) with { CacheDirectory = cache.Folder };
        var asking = plain with { WordTimings = true };

        await new Narrator(plain, _ => timed, new Second(), cache).SpeakAsync(Steps("Pierwsze zdanie."), Path.Combine(root, "a"), Ct);
        var old = await new Narrator(asking, _ => timed, new Second(), cache).SpeakAsync(Steps("Pierwsze zdanie."), Path.Combine(root, "b"), Ct);
        var fresh = await new Narrator(asking, _ => timed, new Second(), cache).SpeakAsync(Steps("Drugie zdanie."), Path.Combine(root, "c"), Ct);
        var again = await new Narrator(asking, _ => timed, new Second(), cache).SpeakAsync(Steps("Drugie zdanie."), Path.Combine(root, "d"), Ct);

        Assert.Equal(2, timed.Spoken);
        Assert.Equal(0, old.Spoken);
        Assert.Null(old.Voice.Languages["pl"].Steps[0].Clips[0].Words);
        Assert.Equal(["Drugie", "zdanie."], fresh.Voice.Languages["pl"].Steps[0].Clips[0].Words!.Select(w => w.Word));
        Assert.Equal(0, again.Spoken);
        Assert.Equal(["Drugie", "zdanie."], again.Voice.Languages["pl"].Steps[0].Clips[0].Words!.Select(w => w.Word));
    }

    /// <summary>
    /// Why: the PLS file spelled a word char by char and dropped a letter outside the basic plane (two
    /// chars, neither a letter alone); it now takes the same letters the ElevenLabs dictionary does.
    /// </summary>
    [Fact]
    public void Pls_spells_the_letters_the_elevenlabs_dictionary_spells()
    {
        var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry> { ["VX\U0001D4B3"] = new() { Spell = true } },
        });

        XNamespace ns = "http://www.w3.org/2005/01/pronunciation-lexicon";
        var alias = XDocument.Parse(LexiconTool.Pls(lexicon, Language.Parse("pl"), out _)).Root!.Element(ns + "lexeme")!.Element(ns + "alias")!.Value;
        var rule = new ElevenLabsDictionaries(lexicon, "My Tutorials", root).Rules(Language.Parse("pl"), phonemes: false).Single()!;

        Assert.Equal("V X \U0001D4B3", alias);
        Assert.Equal("V-X-\U0001D4B3", rule["alias"]!.GetValue<string>());
    }

    // --- material ------------------------------------------------------------------------------

    private static RenderConfig Render(VoiceChoice voice) => new()
    {
        Languages = [Language.Parse("pl")],
        Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("pl")] = voice },
        Lexicon = LexiconTests.Polish,
    };

    private static StepsDocument Steps(params string[] cues) => new(
        Json.FormatVersion,
        "lexicon",
        0,
        0,
        false,
        ["pl"],
        new Dictionary<string, string> { ["pl"] = "Słownik" },
        [.. cues.Select((cue, i) => new StepEntry(i + 1, "action", new Dictionary<string, LineEntry> { ["pl"] = new(null, [cue]) }))]);

    private class Writing : ISpeechEngine
    {
        public string? LastText { get; private set; }

        public int Spoken { get; private set; }

        public string Extension => "wav";

        public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken cancellationToken)
        {
            LastText = text;
            Spoken++;
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            File.WriteAllText(outputPath, text);

            return Task.CompletedTask;
        }
    }

    /// <summary>An engine that says when each word was said: one second a word.</summary>
    private sealed class Timed : Writing, ISpeechEngine
    {
        public async Task<SpeechResult> SpeakAsync(SpeechRequest request, CancellationToken cancellationToken)
        {
            await SpeakAsync(request.Line.PlainText, request.Voice.Voice, request.Language, request.OutputPath, cancellationToken);

            var words = request.Line.PlainText.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            return new SpeechResult(request.WordTimings ? [.. words.Select((w, i) => new VoiceWord(w, i * 1000, (i + 1) * 1000))] : null);
        }
    }

    private sealed class Second : IDurationProbe
    {
        public Task<int> MeasureAsync(string path, CancellationToken cancellationToken) => Task.FromResult(1000);
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }
}

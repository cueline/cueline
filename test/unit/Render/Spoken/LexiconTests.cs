using System.Globalization;
using System.Xml.Linq;

using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;
using Cueline.Render.Speech;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// The lexicon's matching rules, with the design's own examples. Each test feeds the text-substitution
/// path — what Piper and every engine without SSML is sent — because that is the reading every other
/// engine falls back on.
/// </summary>
public sealed class LexiconTests
{
    internal static readonly Lexicon Polish = new(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
    {
        ["pl"] = new Dictionary<string, LexiconEntry>
        {
            ["Zorbic"] = new() { Say = "Zorpik" },
            ["MEPS"] = new() { Say = "Meps" },
            ["MEPS-A"] = new() { Say = "Meps A", Ipa = "ˈmɛps ˈa" },
            ["NIP"] = new() { Spell = true },
            ["Page Object"] = new() { Lang = "en-US" },
        },
        ["en"] = new Dictionary<string, LexiconEntry>
        {
            ["MEPS"] = new() { Say = "meps" },
        },
    });

    /// <summary>
    /// Why: the sentence the whole design was agreed on. A full entry beats the rule (MEPS-A is
    /// "Meps A", not "Meps" plus something), an inflected form keeps its ending (Zorbicu is
    /// "Zorpiku"), and a spelled word is sent as its letters to an engine that cannot spell.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Says_the_agreed_sentence_as_text()
        => Assert.Equal(
            "Otwórz okno Meps A w Zorpiku, a potem wpisz N-I-P.",
            Text("Otwórz okno MEPS-A w Zorbicu, a potem wpisz NIP."));

    /// <summary>
    /// Why: the longest headword wins — MEPS-A is a different name from MEPS and must never come out as
    /// "Meps" followed by a stray "A" read as an ending ("mepsa").
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Prefers_the_longest_entry()
    {
        Assert.Equal("Meps A i Meps", Text("MEPS-A i MEPS"));
        Assert.Equal("MEPS-A", Assert.IsType<TermPart>(Polish.Find("MEPS-A", Language.Parse("pl")).Single()).Key);
    }

    /// <summary>
    /// Why: Polish inflects product names. An ending in small letters, written with a hyphen or without,
    /// is kept after the spoken headword, and the hyphen is not said.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_an_ending_in_small_letters_with_or_without_a_hyphen()
    {
        Assert.Equal("w Zorpiku", Text("w Zorbicu"));
        Assert.Equal("w Mepsie", Text("w MEPS-ie"));
        Assert.Equal("z Zorpikiem.", Text("z Zorbiciem."));
    }

    /// <summary>
    /// Why: a capital letter (or a digit) after a hyphen starts another name, never an ending. MEPS-B
    /// without an entry of its own is left exactly as written — and the render says so, instead of
    /// quietly reading "Meps" and a letter.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_a_capital_after_a_hyphen_as_written_and_warns()
    {
        var warnings = new List<string>();

        Assert.Equal("Okno MEPS-B i MEPS-2.", Text("Okno MEPS-B i MEPS-2.", warnings));
        Assert.Contains(warnings, w => w.Contains("'MEPS-B'", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.Contains("'MEPS-2'", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: matching ignores case but starts at a word boundary. "meps" in lower case is MEPS, and MEPSY,
    /// written in capitals, is MEPS with its ending; MEPS inside another word, and a headword whose
    /// ending runs into a digit, are somebody else's words.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Touches_only_whole_words_in_any_case()
        => Assert.Equal("Meps, XMEPS, Mepsy, Zorbicx2 i Meps.", Text("meps, XMEPS, MEPSY, Zorbicx2 i MEPS."));

    /// <summary>
    /// Why: each language has its own lexicon — the same word sounds right in one and wrong in
    /// another. A regional code reads its language's words when it has none of its own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_each_language_from_its_own_words()
    {
        Assert.Equal("Open meps.", Text("Open MEPS.", language: "en"));
        Assert.Equal("Open Zorbic.", Text("Open Zorbic.", language: "en"));
        Assert.Equal("Otwórz Meps.", Text("Otwórz MEPS.", language: "pl-PL"));
        Assert.Equal("Abre MEPS.", Text("Abre MEPS.", language: "es"));
    }

    /// <summary>
    /// Why: "forms" covers what the rule gets wrong. A form is a headword of its own, so it wins over
    /// the rule by length.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Uses_a_listed_form_before_the_rule()
    {
        var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry>
            {
                ["MEPS"] = new() { Say = "Meps", Forms = new() { ["MEPS-ie"] = "Mepsiu" } },
            },
        });

        Assert.Equal("w Mepsiu, z Mepsem", Plain(lexicon, "w MEPS-ie, z MEPS-em", "pl"));
    }

    /// <summary>
    /// Why: text without a single lexicon word must come back as one piece holding exactly the same
    /// characters — it is what keeps the key of every sentence already said.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Gives_back_a_sentence_without_lexicon_words_untouched()
    {
        const string text = "  Kliknij\n  Zapisz,  a potem: (mops, XNIP)  ";

        Assert.Equal(text, Assert.IsType<PlainPart>(Polish.Find(text, Language.Parse("pl")).Single()).Text);
        Assert.True(Directives.Read(text, Language.Parse("pl"), Polish).IsPlain);
    }

    /// <summary>
    /// Why: subtitles, the guide and titles show the text as written. The lexicon changes only what
    /// the narrator hears; the viewer's text goes through Pronunciation.Write, which never sees it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_the_screen_text_as_written()
    {
        const string text = "Otwórz okno MEPS-A w Zorbicu, a potem wpisz NIP.";

        Assert.Equal(text, Pronunciation.None.Write(text));
    }

    /// <summary>
    /// Why: an entry that cannot mean anything is refused when cueline.json is read, with the entry
    /// named — not discovered in a finished film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("{}", "says nothing")]
    [InlineData("""{ "say": "" }""", "say is empty")]
    [InlineData("""{ "spell": true, "say": "N I P" }""", "both \"spell\" and \"say\"")]
    [InlineData("""{ "lang": "English" }""", "not a language code")]
    public void Refuses_an_entry_that_means_nothing(string entry, string message)
    {
        var config = System.Text.Json.JsonSerializer.Deserialize<ProjectConfig>(
            $$"""{ "lexicon": { "pl": { "NIP": {{entry}} } } }""",
            new System.Text.Json.JsonSerializerOptions { Converters = { new LexiconEntryConverter() }, PropertyNameCaseInsensitive = true })!;

        var error = Assert.Throws<ProjectConfigException>(() => config.ForRendering(Path.GetTempPath()));

        Assert.Contains("lexicon.pl.NIP", error.Message, StringComparison.Ordinal);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the short form ("Zorbic": "Zorpik") and the full entry are both how cueline.json writes
    /// a word, and both have to be read from the file as the design writes them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_both_ways_of_writing_an_entry_from_cueline_json()
    {
        var root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
                {
                  "languages": ["pl"],
                  "lexicon": {
                    "pl": {
                      "Zorbic": "Zorpik",
                      "MEPS-A": { "say": "Meps A", "ipa": "ˈmɛps ˈa" },
                      "NIP": { "spell": true },
                      "Page Object": { "lang": "en-US" },
                      "MEPS": { "say": "Meps", "forms": { "MEPS-ie": "Mepsie" } }
                    }
                  }
                }
                """);

            var lexicon = ProjectConfig.Load(root).Lexicon["pl"];

            Assert.Equal("Zorpik", lexicon["Zorbic"].Say);
            Assert.Equal("ˈmɛps ˈa", lexicon["MEPS-A"].Ipa);
            Assert.True(lexicon["NIP"].Spell);
            Assert.Equal("en-US", lexicon["Page Object"].Lang);
            Assert.Equal("Mepsie", lexicon["MEPS"].Forms!["MEPS-ie"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Why: a word written twice — as a headword and as another word's form — would make the order of
    /// the file decide which wins. It is refused when cueline.json is read.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_a_word_written_twice()
    {
        var error = Assert.Throws<ProjectConfigException>(() => new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry>
            {
                ["MEPS"] = new() { Say = "Meps", Forms = new() { ["MEPS-ie"] = "Mepsie" } },
                ["MEPS-ie"] = new() { Say = "Mepsiu" },
            },
        }));

        Assert.Contains("'MEPS-ie' twice", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a lexicon entry of the wrong shape is a cueline.json that cannot be read, said as such —
    /// not an exception from inside Cueline, and not a value silently dropped.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("""{ "say": 5 }""")]
    [InlineData("""{ "spell": "true" }""")]
    [InlineData("""{ "forms": [] }""")]
    [InlineData("""{ "forms": { "a": "x", "a": "y" } }""")]
    [InlineData("""{ "forms": { "a": 1 } }""")]
    [InlineData("5")]
    public void Refuses_an_entry_of_the_wrong_shape_as_unreadable_json(string entry)
    {
        var root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        try
        {
            File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), $$"""{ "lexicon": { "pl": { "NIP": {{entry}} } } }""");

            Assert.Throws<ProjectConfigException>(() => ProjectConfig.Load(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Why: a story writes a word at the start of a sentence, in a heading's capitals or in the middle of
    /// prose, and an entry written once has to be found in each. Every kind of plain entry ignores case,
    /// and the same in every culture: in Turkish "VILOX" lowered is not "vilox", yet it is found.
    /// </summary>
    [Fact]
    public void Finds_a_plain_entry_in_any_case_in_every_culture()
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
            {
                ["pl"] = new Dictionary<string, LexiconEntry>
                {
                    ["vilox"] = new() { Say = "wiloks" },
                    ["Klóbat"] = new() { Ipa = "ˈklubat" },
                    ["Page Object"] = new() { Lang = "en-US" },
                },
            });

            Assert.Equal("Meps, Meps i Zorpik.", Text("meps, Meps i ZORBIC."));
            Assert.Equal("wiloks, wiloks", Plain(lexicon, "VILOX, Vilox", "pl"));
            Assert.Equal(["Klóbat", "Page Object"], lexicon.Find("KLÓBAT i page object", Language.Parse("pl")).OfType<TermPart>().Select(t => t.Key));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    /// <summary>
    /// Why: a spelled entry is an acronym, and the same letters in small type are a word: "nip" must
    /// never come out as N-I-P.
    /// </summary>
    [Fact]
    public void Spells_only_the_word_written_as_the_entry()
        => Assert.Equal("nip, Nip i N-I-P.", Text("nip, Nip i NIP."));

    /// <summary>
    /// Why: two entries that differ only in case are both kept, so which one a word gets must not depend
    /// on the file's order: the one written exactly as the text wins, a word written like neither gets
    /// the first in ordinal order, and a longer entry still beats a shorter one with an ending.
    /// </summary>
    [Fact]
    public void Prefers_the_entry_written_as_the_text_and_then_the_longer_one()
    {
        var entries = new (string Word, string Say)[] { ("trefon", "mały"), ("Trefon", "duży"), ("trefony", "trefony") };

        foreach (var order in new[] { entries, entries.Reverse().ToArray() })
        {
            var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
            {
                ["pl"] = order.ToDictionary(e => e.Word, e => new LexiconEntry { Say = e.Say }),
            });

            Assert.Equal("mały, duży, duży, trefony, trefony, małyem", Plain(lexicon, "trefon, Trefon, TREFON, Trefony, TREFONY, trefonem", "pl"));
        }
    }

    /// <summary>
    /// Why: some words are one thing in capitals and another in small letters (a name, and the
    /// same letters as an ordinary word). "matchCase" keeps such an entry to the case it is written in, its forms too, and it
    /// survives being read from cueline.json and written back.
    /// </summary>
    [Fact]
    public void Keeps_an_entry_with_matchCase_to_its_written_case()
    {
        var options = new System.Text.Json.JsonSerializerOptions { Converters = { new LexiconEntryConverter() } };
        var entry = System.Text.Json.JsonSerializer.Deserialize<LexiconEntry>(
            """{ "say": "Gruks", "matchCase": true, "forms": { "Gruxem": "Gruksem" } }""", options)!;
        var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry> { ["Grux"] = entry },
        });

        Assert.True(entry.MatchCase);
        Assert.Contains("\"matchCase\":true", System.Text.Json.JsonSerializer.Serialize(entry, options), StringComparison.Ordinal);
        Assert.Equal("grux, GRUX, gruxem, Gruks, Gruksem i Gruksu", Plain(lexicon, "grux, GRUX, gruxem, Grux, Gruxem i Gruxu", "pl"));
    }

    /// <summary>
    /// Why: an ending is written in the case of its word — "MEPSY" in a heading is MEPS inflected, said
    /// with the ending in small letters. A small letter after capitals is still an ending, a capital
    /// after a word in small letters is not, and a capital after a hyphen is still another name.
    /// </summary>
    [Fact]
    public void Takes_an_ending_in_the_case_of_its_word()
    {
        var warnings = new List<string>();

        Assert.Equal("Mepsy, Mepsie, Mepsie, MepsY i MEPS-IE.", Text("MEPSY, MEPSie, meps-ie, MepsY i MEPS-IE.", warnings));
        Assert.Contains(warnings, w => w.Contains("'MEPS-IE'", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: an acronym runs into longer ones — JSON starts with JS, SQLITE with SQL — so a capital after a
    /// spelled entry is another word, never an ending, and the word is read as written. Only a plain entry,
    /// found in any case, takes an ending in capitals: MEPSY is still MEPS inflected.
    /// </summary>
    [Fact]
    public void Leaves_a_longer_acronym_after_a_spelled_entry_alone()
    {
        var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry>
            {
                ["JS"] = new() { Spell = true },
                ["SQL"] = new() { Spell = true },
                ["MEPS"] = new() { Say = "Meps" },
            },
        });

        Assert.Equal("JSON, SQLITE, J-S, S-Q-L i Mepsy.", Plain(lexicon, "JSON, SQLITE, JS, SQL i MEPSY.", "pl"));
    }

    /// <summary>
    /// Why: a PLS file and an ElevenLabs dictionary would find a word only in the case it is written
    /// in. PLS gets a grapheme for each case variant — no spelling twice, an exact headword keeping its
    /// own and a spelling both could take going where the lexicon sends it — and ElevenLabs a rule that says it is not case-sensitive; a spelled word or an entry with
    /// matchCase stays as written in both.
    /// </summary>
    [Fact]
    public void Gives_dictionaries_every_case_of_a_word_found_in_any_case()
    {
        var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry>
            {
                ["Zorbic"] = new() { Say = "Zorpik", Forms = new() { ["Zorbicu"] = "Zorpiku" } },
                ["meps"] = new() { Say = "meps" },
                ["MEPS"] = new() { Say = "Meps" },
                ["NIP"] = new() { Spell = true },
                ["Grux"] = new() { Say = "Gruks", MatchCase = true },
            },
        });

        XNamespace ns = "http://www.w3.org/2005/01/pronunciation-lexicon";
        var lexemes = XDocument.Parse(LexiconTool.Pls(lexicon, Language.Parse("pl"), out _)).Root!.Elements(ns + "lexeme")
            .ToDictionary(l => l.Element(ns + "grapheme")!.Value, l => l.Elements(ns + "grapheme").Select(g => g.Value).ToList());

        Assert.Equal(["Zorbic", "zorbic", "ZORBIC"], lexemes["Zorbic"]);
        Assert.Equal(["Zorbicu", "zorbicu", "ZORBICU"], lexemes["Zorbicu"]);
        Assert.Equal(["MEPS", "Meps"], lexemes["MEPS"]);
        Assert.Equal(["meps"], lexemes["meps"]);
        Assert.Equal(["NIP"], lexemes["NIP"]);
        Assert.Equal(["Grux"], lexemes["Grux"]);
        Assert.Equal(lexemes.Values.Sum(g => g.Count), lexemes.Values.SelectMany(g => g).Distinct(StringComparer.Ordinal).Count());

        var rules = new ElevenLabsDictionaries(lexicon, "My Tutorials", Path.GetTempPath()).Rules(Language.Parse("pl"), phonemes: false)
            .ToDictionary(r => r!["string_to_replace"]!.GetValue<string>(), r => r!["case_sensitive"]?.GetValue<bool>());

        Assert.False(rules["Zorbic"]);
        Assert.False(rules["Zorbicu"]);
        Assert.Null(rules["NIP"]);
        Assert.Null(rules["Grux"]);
    }

    /// <summary>
    /// Why: a form that carries its own ipa is a headword of its own with an ipa — an engine that takes
    /// phonemes gets them for the form (with the form's say as the fallback), and one that does not gets
    /// the say. No warning: the form has the phonemes the headword cannot lend it.
    /// </summary>
    [Fact]
    public void Says_a_form_from_its_own_phonemes()
    {
        var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry>
            {
                ["Trefon"] = new()
                {
                    Say = "Trefon",
                    Ipa = "ˈtrɛfɔn",
                    Forms = new() { ["Trefonowi"] = new LexiconForm { Say = "Trefonowi", Ipa = "trɛˈfɔnɔvi" }, ["Trefony"] = "Trefony" },
                },
            },
        });
        var warnings = new List<string>();
        var phonemes = SpeechAdapter.Adapt(
            Directives.Read("Trefonowi i Trefony", Language.Parse("pl"), lexicon), new SpeechCapabilities(Alias: true, Phonemes: true), Language.Parse("pl"), "azure", warnings);

        Assert.Equal(new PhonemeNode("Trefonowi", "trɛˈfɔnɔvi", "Trefonowi"), phonemes.Nodes.OfType<PhonemeNode>().Single());
        Assert.Empty(warnings);
        Assert.Equal("Trefonowi i Trefony", Plain(lexicon, "Trefonowi i Trefony", "pl"));
    }

    /// <summary>
    /// Why: a form with an ipa and no say, said by an engine without phonemes, is read as written and the
    /// render says so — the same as for a headword.
    /// </summary>
    [Fact]
    public void Warns_for_a_form_with_phonemes_and_nothing_to_fall_back_on()
    {
        var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry>
            {
                ["Zorbic"] = new() { Say = "Zorpik", Forms = new() { ["Zorbicu"] = new LexiconForm { Ipa = "ˈzɔrbiku" } } },
            },
        });
        var warnings = new List<string>();
        var line = SpeechAdapter.Adapt(Directives.Read("w Zorbicu", Language.Parse("pl"), lexicon), SpeechCapabilities.None, Language.Parse("pl"), "piper", warnings);

        Assert.Equal("w Zorbicu", line.PlainText);
        Assert.Single(warnings);
    }

    /// <summary>
    /// Why: a form is written as a string (the old way) or as { say, ipa }; both are read from cueline.json,
    /// written back the way they were, and a form with nothing to say is refused and an unknown field is ignored, as in an entry.
    /// </summary>
    [Fact]
    public void Reads_a_form_as_a_string_or_as_say_and_ipa()
    {
        const string json = """{ "say": "Zorpik", "forms": { "Zorbicu": "Zorpiku", "Zorbice": { "say": "Zorpice", "ipa": "ˈzɔrbit͡sɛ" } } }""";
        var entry = System.Text.Json.JsonSerializer.Deserialize<LexiconEntry>(json, Written)!;

        Assert.Equal("Zorpiku", entry.Forms!["Zorbicu"].Say);
        Assert.Null(entry.Forms["Zorbicu"].Ipa);
        Assert.Equal(new LexiconForm { Say = "Zorpice", Ipa = "ˈzɔrbit͡sɛ" }, entry.Forms["Zorbice"]);
        Assert.Equal(
            """{"say":"Zorpik","forms":{"Zorbicu":"Zorpiku","Zorbice":{"say":"Zorpice","ipa":"ˈzɔrbit͡sɛ"}}}""",
            System.Text.Json.JsonSerializer.Serialize(entry, Written).Replace("\u02C8", "ˈ").Replace("\u0361", "͡").Replace("\u025B", "ɛ").Replace("\u0254", "ɔ"));
        var ignored = System.Text.Json.JsonSerializer.Deserialize<LexiconEntry>("""{ "forms": { "Zorbicu": { "say": "Zorpiku", "spell": true } } }""", Written)!;
        Assert.Equal(new LexiconForm { Say = "Zorpiku" }, ignored.Forms!["Zorbicu"]);
        Assert.Throws<ProjectConfigException>(() => new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry> { ["Zorbic"] = new() { Say = "Zorpik", Forms = new() { ["Zorbicu"] = new LexiconForm() } } },
        }));
    }

    /// <summary>
    /// Why: the PLS export and the ElevenLabs dictionary treat a form like a headword — an alias for a say,
    /// a phoneme for an ipa alone (ElevenLabs only where the model reads phonemes).
    /// </summary>
    [Fact]
    public void Gives_dictionaries_a_form_the_rule_a_headword_would_get()
    {
        var lexicon = new Lexicon(new Dictionary<string, IReadOnlyDictionary<string, LexiconEntry>>
        {
            ["pl"] = new Dictionary<string, LexiconEntry>
            {
                ["Zorbic"] = new()
                {
                    Say = "Zorpik",
                    Forms = new() { ["Zorbicu"] = new LexiconForm { Ipa = "ˈzɔrbiku" }, ["Zorbice"] = new LexiconForm { Say = "Zorpice", Ipa = "ˈzɔrbit͡sɛ" } },
                },
            },
        });

        XNamespace ns = "http://www.w3.org/2005/01/pronunciation-lexicon";
        var lexemes = XDocument.Parse(LexiconTool.Pls(lexicon, Language.Parse("pl"), out _)).Root!.Elements(ns + "lexeme")
            .ToDictionary(l => l.Element(ns + "grapheme")!.Value, l => l.Elements().Last());

        Assert.Equal(ns + "alias", lexemes["Zorbice"].Name);
        Assert.Equal(ns + "phoneme", lexemes["Zorbicu"].Name);
        Assert.Equal("ˈzɔrbiku", lexemes["Zorbicu"].Value);

        var dictionaries = new ElevenLabsDictionaries(lexicon, "My Tutorials", Path.GetTempPath());

        Assert.Equal(
            ["Zorbic:alias", "Zorbice:alias", "Zorbicu:phoneme"],
            dictionaries.Rules(Language.Parse("pl"), phonemes: true).Select(r => $"{r!["string_to_replace"]}:{r["type"]}"));
        Assert.Equal(2, dictionaries.Rules(Language.Parse("pl"), phonemes: false).Count);
    }

    private static readonly System.Text.Json.JsonSerializerOptions Written = new(ProjectConfig.Reading)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static string Text(string text, List<string>? warnings = null, string language = "pl")
        => SpeechAdapter.Adapt(Directives.Read(text, Language.Parse(language), Polish, warnings), SpeechCapabilities.None, Language.Parse(language), "piper", warnings).PlainText;

    private static string Plain(Lexicon lexicon, string text, string language)
        => SpeechAdapter.Adapt(Directives.Read(text, Language.Parse(language), lexicon), SpeechCapabilities.None, Language.Parse(language), "piper").PlainText;
}

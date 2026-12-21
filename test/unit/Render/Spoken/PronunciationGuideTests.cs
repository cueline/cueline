using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>
/// The worked example of docs/pronunciation.md: a made-up word, "trefon", that a Polish narrator would
/// read as English, given "lang" and "ipa" for each of its forms. The entry is the one the page prints,
/// read as cueline.json reads it, so the page cannot promise what the lexicon does not do.
/// </summary>
public sealed class PronunciationGuideTests
{
    /// <summary>The entry exactly as docs/pronunciation.md writes it.</summary>
    private const string Entry = """
        {
          "lexicon": {
            "pl": {
              "trefon":    { "lang": "pl", "ipa": "ˈtrɛfɔn" },
              "trefony":   { "lang": "pl", "ipa": "trɛˈfɔnɨ" },
              "trefonów":  { "lang": "pl", "ipa": "trɛfɔˈnuf" },
              "trefonem":  { "lang": "pl", "ipa": "trɛˈfɔnɛm" },
              "trefonach": { "lang": "pl", "ipa": "trɛˈfɔnax" },
              "trefonom":  { "lang": "pl", "ipa": "trɛˈfɔnɔm" },
              "trefonami": { "lang": "pl", "ipa": "trɛfɔˈnamʲi" }
            }
          }
        }
        """;

    private const string Sentence = "Trefony: trefon, trefony, trefonów, trefonem, trefonach, trefonom, trefonami, trefonowi.";

    private static readonly Language Polish = Language.Parse("pl");

    /// <summary>
    /// Why: "trefon" needs no other spelling, only to be said as Polish. IPA goes only with the word an
    /// entry writes, so each form is a headword of its own and wins over "trefon" with an ending by
    /// length; an engine that takes phonemes and a language (Azure multilingual, Google) gets both for
    /// every form, and a form with no headword ("trefonowi") still gets the language. Case does not
    /// matter, so "Trefony" at the start of the sentence gets the IPA of "trefony" with no entry of its own.
    /// </summary>
    [Fact]
    public void Sends_every_form_its_own_phonemes_inside_Polish()
    {
        var nodes = Adapt(new SpeechCapabilities(Alias: true, Phonemes: true, Language: true), out var warnings)
            .OfType<LanguageNode>().ToList();

        Assert.All(nodes, n => Assert.Equal(Polish, n.Language));
        Assert.Equal(
            ["trɛˈfɔnɨ", "ˈtrɛfɔn", "trɛˈfɔnɨ", "trɛfɔˈnuf", "trɛˈfɔnɛm", "trɛˈfɔnax", "trɛˈfɔnɔm", "trɛfɔˈnamʲi"],
            nodes.SelectMany(n => n.Inner).OfType<PhonemeNode>().Select(p => p.Ipa));
        Assert.Equal(new WordsNode("trefonowi"), Assert.Single(nodes[^1].Inner));
        Assert.Equal(new PhonemeNode("Trefony", "trɛˈfɔnɨ", "Trefony"), nodes[0].Inner.OfType<PhonemeNode>().First());
        Assert.Empty(warnings);
    }

    /// <summary>
    /// Why: a voice that cannot switch language inside a sentence (Azure's Polish voices, Google Chirp)
    /// still takes phonemes, so the IPA alone keeps every headword Polish. A form with no headword
    /// ("trefonowi") has no phonemes, so it is read in the sentence's language — and the render says so.
    /// </summary>
    [Fact]
    public void Sends_the_phonemes_where_the_voice_cannot_switch_language()
    {
        var nodes = Adapt(new SpeechCapabilities(Alias: true, Phonemes: true), out var warnings);

        Assert.Equal(8, nodes.OfType<PhonemeNode>().Count());
        Assert.DoesNotContain(nodes, n => n is LanguageNode);
        Assert.Contains("'trefonowi'", Assert.Single(warnings), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an engine that reads only text (Piper, OpenAI, ElevenLabs) takes neither phonemes nor a
    /// language, and the page says so: the sentence goes as written, never with a made-up respelling,
    /// and the render warns for every word it could not say as asked.
    /// </summary>
    [Fact]
    public void Leaves_the_text_as_written_for_an_engine_that_reads_only_text()
    {
        var warnings = new List<string>();
        var line = SpeechAdapter.Adapt(Directives.Read(Sentence, Polish, Lexicon()), SpeechCapabilities.None, Polish, "piper", warnings);

        Assert.Equal(Sentence, line.PlainText);
        Assert.Equal(9, warnings.Count);
        Assert.All(warnings, w => Assert.Contains("cannot switch language", w, StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: the tests above prove what the page promises only while they read the entry the page
    /// prints. The page's JSON block is read here and must be the same entry, key for key.
    /// </summary>
    [Fact]
    public void Reads_the_entry_the_page_prints()
    {
        var page = File.ReadAllText(Path.Combine(SourceTree.Root, "docs", "pronunciation.md")).ReplaceLineEndings("\n");
        var example = page[page.IndexOf("## Example: ", StringComparison.Ordinal)..];
        var start = example.IndexOf("```json\n", StringComparison.Ordinal) + "```json\n".Length;
        var block = example[start..example.IndexOf("\n```", start, StringComparison.Ordinal)];

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Entry), JsonNode.Parse(block)));
    }

    private static IReadOnlyList<SpokenNode> Adapt(SpeechCapabilities can, out List<string> warnings)
    {
        warnings = [];
        return SpeechAdapter.Adapt(Directives.Read(Sentence, Polish, Lexicon()), can, Polish, "azure", warnings).Nodes;
    }

    private static Lexicon Lexicon()
        => JsonSerializer.Deserialize<ProjectConfig>(
                Entry,
                new JsonSerializerOptions { Converters = { new LexiconEntryConverter() }, PropertyNameCaseInsensitive = true })!
            .ForRendering(Path.GetTempPath()).Lexicon;
}

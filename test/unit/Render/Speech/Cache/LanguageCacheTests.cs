using Cueline.Artifacts;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>
/// Paid clips stay found when languages became canonical: the speech cache key does not change with
/// the case of a language, and a contract file left by an older run is read in canonical form.
/// </summary>
public sealed class LanguageCacheTests : IDisposable
{
    private const string Sentence = "Open the customer list.";

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// Why: a film in "en-GB" was keyed "en-gb" before languages were canonical; the key of the
    /// canonical "en-GB" is that same key, and the key of "en" is exactly the one it always was.
    /// </summary>
    [Fact]
    public void The_key_does_not_change_with_the_case_of_the_language()
    {
        Assert.Equal(
            SpeechKey.For(Sentence, "piper", "en_US-amy-medium", "en-gb"),
            SpeechKey.For(Sentence, "piper", "en_US-amy-medium", "en-GB"));
        Assert.Equal(
            "cc5f270d1755c8a9b8d198fab0d81d6684c87f9929136698405ae387012ecaff-piper-en_us-amy-medium-en",
            SpeechKey.For(Sentence, "piper", "en_US-amy-medium", "en"));
    }

    /// <summary>
    /// Why: steps.json and voice.json left by a run before languages were canonical name "en-gb"; read,
    /// they name "en-GB", so a render does not stop on the project's languages before they are written again.
    /// </summary>
    [Fact]
    public void An_older_contract_file_is_read_in_canonical_form()
    {
        Directory.CreateDirectory(folder);
        var steps = Path.Combine(folder, "steps.json");
        var voice = Path.Combine(folder, "voice.json");
        File.WriteAllText(steps, """
            { "cueline": "1", "slug": "s", "order": 0, "skipUntilStep": 0, "perLanguage": false, "languages": ["en-gb", "pl"],
              "titles": { "en-gb": "T", "pl": "U" }, "steps": [ { "n": 1, "kind": "action", "lines": { "en-gb": { "cues": ["Hi."] } } } ] }
            """);
        File.WriteAllText(voice, """{ "cueline": "1", "slug": "s", "languages": { "en-gb": { "voice": "v", "steps": [] } }, "longestPerStep": {} }""");

        var read = Json.Read<StepsDocument>(steps);

        Assert.Equal(["en-GB", "pl"], read.Languages);
        Assert.Equal(["en-GB", "pl"], read.Titles.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["en-GB"], Assert.Single(read.Steps).Lines!.Keys);
        Assert.Equal(["en-GB"], Json.Read<VoiceDocument>(voice).Languages.Keys);
    }

    /// <summary>Why: a file already canonical reads exactly as it is, the same document.</summary>
    [Fact]
    public void A_canonical_contract_file_reads_as_it_is()
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "steps.json");
        File.WriteAllText(path, Json.ToText(Steps(Sentence)));

        Assert.Equal(Json.ToText(Steps(Sentence)), Json.ToText(Json.Read<StepsDocument>(path)));
    }

    private static StepsDocument Steps(string cue) => new(
        Json.FormatVersion,
        "keys",
        0,
        0,
        false,
        ["en"],
        new Dictionary<string, string> { ["en"] = "Keys" },
        [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, [cue]) })]);
}

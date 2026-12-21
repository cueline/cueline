using Cueline.Artifacts;
using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

public sealed class NarratorTests : IDisposable
{
    private readonly string folder = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Speaks_every_language_the_story_is_written_in()
    {
        var result = await Speak();

        Assert.Equal(["en", "pl"], result.Voice.Languages.Keys.Order());
        Assert.All(result.Voice.Languages.Values, l => Assert.NotEmpty(l.Steps));
    }

    [Fact]
    public async Task Writes_a_file_for_every_paragraph()
    {
        var result = await Speak();

        var second = result.Voice.Languages["en"].Steps.Single(s => s.N == 2);

        Assert.Equal(2, second.Clips.Count);
        Assert.All(second.Clips, c => Assert.True(File.Exists(Path.Combine(folder, c.File)), c.File));
    }

    /// <summary>
    /// A paragraph break is a breath, and the step is longer for it. Without this the recorder
    /// would move on while the narrator is still between sentences.
    /// </summary>
    [Fact]
    public async Task Counts_the_breath_between_paragraphs_into_the_step()
    {
        var result = await Speak();

        var second = result.Voice.Languages["en"].Steps.Single(s => s.N == 2);

        Assert.Equal(second.Clips.Sum(c => c.Ms) + 400, second.Ms);
    }

    /// <summary>
    /// One recording serves every language, so a step has to stay on screen for the longest of its
    /// sentences. Here the Polish is deliberately the longer one.
    /// </summary>
    [Fact]
    public async Task Reports_the_longest_of_the_languages_for_each_step()
    {
        var result = await Speak();

        var english = result.Voice.Languages["en"].Steps.Single(s => s.N == 1).Ms;
        var polish = result.Voice.Languages["pl"].Steps.Single(s => s.N == 1).Ms;

        Assert.True(polish > english, "the Polish line is meant to be the longer one here");
        Assert.Equal(polish, result.Voice.LongestPerStep["1"]);
    }

    [Fact]
    public async Task Says_nothing_twice()
    {
        var cache = new SpeechCache(Path.Combine(folder, "cache"));
        var engine = new CountingEngine();

        await Speak(engine, cache, Path.Combine(folder, "first"));
        var second = await Speak(engine, cache, Path.Combine(folder, "second"));

        Assert.Equal(0, second.Spoken);
        Assert.True(second.Cached > 0);
        Assert.Equal(second.Cached, engine.Spoken);
    }

    [Fact]
    public async Task Counts_what_it_had_to_say_and_what_it_already_had()
    {
        var result = await Speak();

        Assert.Equal(0, result.Cached);
        Assert.True(result.Spoken > 0);
        Assert.True(result.Characters > 0);
    }

    /// <summary>
    /// "eng" for "en" is a typo. The alternative to stopping is a film in a language nobody asked
    /// for, discovered by watching it.
    /// </summary>
    [Fact]
    public async Task Refuses_a_language_the_project_does_not_ship()
    {
        var steps = new StepsDocument(
            Json.FormatVersion, "typo", 0, 0, false, ["eng"],
            new Dictionary<string, string> { ["eng"] = "Typo" },
            [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["eng"] = new(null, ["Hello."]) })]);

        var error = await Assert.ThrowsAsync<RenderException>(
            () => Narrator().SpeakAsync(steps, folder, TestContext.Current.CancellationToken));

        Assert.Contains("'eng'", error.Message);
    }

    // --- material ------------------------------------------------------------------------------

    private Task<NarrationResult> Speak() => Speak(new CountingEngine(), Cache(), folder);

    private async Task<NarrationResult> Speak(ISpeechEngine engine, SpeechCache cache, string output)
        => await Narrator(engine, cache).SpeakAsync(Steps(), output, TestContext.Current.CancellationToken);

    private Narrator Narrator(ISpeechEngine? engine = null, SpeechCache? cache = null)
        => new(
            new RenderConfig
            {
                Languages = [Language.Parse("en"), Language.Parse("pl")],
                Voices = new Dictionary<Language, VoiceChoice>
                {
                    [Language.Parse("en")] = new("fake", "amy"),
                    [Language.Parse("pl")] = new("fake", "agnieszka"),
                },
                CacheDirectory = Path.Combine(folder, "cache"),
            },
            engines: _ => engine ?? new CountingEngine(),
            probe: new LengthIsDuration(),
            cache: cache ?? Cache());

    private SpeechCache Cache() => new(Path.Combine(folder, "cache"));

    private static StepsDocument Steps() => new(
        Json.FormatVersion,
        "how-to-add-a-customer",
        0,
        0,
        false,
        ["en", "pl"],
        new Dictionary<string, string> { ["en"] = "How to add a customer", ["pl"] = "Jak dodać klienta" },
        [
            new StepEntry(1, "action", new Dictionary<string, LineEntry>
            {
                ["en"] = new("How to add a customer", ["Open the list."]),
                ["pl"] = new("Jak dodać klienta", ["Otwórz listę klientów z menu po lewej stronie."]),
            }),
            new StepEntry(2, "action", new Dictionary<string, LineEntry>
            {
                ["en"] = new(null, ["Click Add.", "Both fields are required."]),
                ["pl"] = new(null, ["Kliknij Dodaj.", "Oba pola są wymagane."]),
            }),
            new StepEntry(null, "offCamera", null),
        ]);

    /// <summary>Writes a file whose bytes stand in for speech, and counts how often it was asked.</summary>
    private sealed class CountingEngine : ISpeechEngine
    {
        public int Spoken { get; private set; }

        public string Extension => "wav";

        public Task SpeakAsync(string text, string voice, Language language, string outputPath, CancellationToken ct)
        {
            Spoken++;

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            File.WriteAllText(outputPath, text);

            return Task.CompletedTask;
        }
    }

    /// <summary>A longer sentence takes longer to say — close enough to be worth asserting on.</summary>
    private sealed class LengthIsDuration : IDurationProbe
    {
        public Task<int> MeasureAsync(string path, CancellationToken ct)
            => Task.FromResult((int)new FileInfo(path).Length * 10);
    }

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }
}

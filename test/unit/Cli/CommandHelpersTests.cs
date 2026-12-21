using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The parts of the commands that decide what is listed, sampled or summed up, each away from the
/// story assembly, the speech engines and ffmpeg it is normally reached through.
/// </summary>
public sealed class CommandHelpersTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public CommandHelpersTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [CuelineStory(Slug = "chaptered", Order = 3)]
    private sealed class Chaptered
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Start").Cue("en", "One.").Cue("pl", "Jeden."),
            Step.Still().Cue("en", "Two.").Cue("pl", "Dwa."),
            Step.Still().Chapter("pl", "Koniec").Cue("en", "Three.").Cue("pl", "Trzy."),
        ];
    }

    [Fact]
    public void A_story_from_an_assembly_is_listed_with_its_numbered_steps_and_chapters()
    {
        var story = StoryReader.Read(typeof(Chaptered));

        var listed = Stories.Describe(new FoundStory(typeof(Chaptered), story));

        Assert.Equal("chaptered", listed.Slug);
        Assert.Equal(typeof(Chaptered).FullName, listed.Type);
        Assert.Equal(nameof(Chaptered), listed.Class);
        Assert.Equal(3, listed.Order);
        Assert.Equal(3, listed.Steps);
        Assert.Equal(["en", "pl"], listed.Languages);
        Assert.Equal([1, 3], listed.Chapters.Select(c => c.Step));
        Assert.Equal("Start", listed.Chapters[0].Titles["en"]);
        Assert.False(listed.Chapters[0].Titles.ContainsKey("pl"));
        Assert.Equal("Koniec", listed.Chapters[1].Titles["pl"]);
    }

    /// <summary>
    /// Why: a story played through "test.command" is listed from the steps.json its tests wrote, and
    /// must read the same as one from an assembly — only the .NET type is not there.
    /// </summary>
    [Fact]
    public void A_story_its_tests_described_is_listed_as_an_assemblys_would_be()
    {
        var story = StoryReader.Read(typeof(Chaptered));
        var fromAssembly = Stories.Describe(new FoundStory(typeof(Chaptered), story));

        var fromTests = Stories.Describe(StepsFile.ToDocument(story));

        Assert.Null(fromTests.Type);
        Assert.Null(fromTests.Class);
        Assert.Equal(fromAssembly.Slug, fromTests.Slug);
        Assert.Equal(fromAssembly.Steps, fromTests.Steps);
        Assert.Equal(fromAssembly.Order, fromTests.Order);
        Assert.Equal(fromAssembly.Chapters.Select(c => (c.Step, string.Join(",", c.Titles))), fromTests.Chapters.Select(c => (c.Step, string.Join(",", c.Titles))));
    }

    [Theory]
    [InlineData("pl", "Dzień dobry.")]
    [InlineData("pl-PL", "Dzień dobry.")]
    [InlineData("de_AT", "Guten Tag.")]
    [InlineData("uk", "Добрий день.")]
    [InlineData("fr", "Bonjour.")]
    [InlineData("es", "Hola.")]
    [InlineData("it", "Buongiorno.")]
    [InlineData("pt", "Olá.")]
    [InlineData("nl", "Goedendag.")]
    [InlineData("cs", "Dobrý den.")]
    [InlineData("en", "Hello.")]
    [InlineData("ja", "Hello.")]
    public void A_sample_is_said_in_its_own_language_where_there_is_a_sentence_for_it(string language, string opening)
        => Assert.StartsWith(opening, Voices.Sentence(Language.Parse(language)), StringComparison.Ordinal);

    [Fact]
    public void A_sample_is_said_in_the_projects_voice_with_its_settings()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural") { Rate = "-8%", Style = "calm" });

        var choice = Voices.Choice(render, Language.Parse("pl"), engine: null, voice: null, rate: null);

        Assert.Equal(("azure", "pl-PL-AgnieszkaNeural", "-8%", "calm"), (choice.Engine, choice.Voice, choice.Rate, choice.Style));
    }

    /// <summary>
    /// Why: a voice is heard before it is written into the file. Another engine named on the command
    /// line takes none of the configured voice's settings, which belong to that voice.
    /// </summary>
    [Fact]
    public void Another_engine_named_on_the_command_line_keeps_nothing_of_the_configured_voice()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural") { Rate = "-8%", Style = "calm" });

        var choice = Voices.Choice(render, Language.Parse("pl"), engine: "piper", voice: "pl_PL-gosia-medium", rate: null);

        Assert.Equal(("piper", "pl_PL-gosia-medium"), (choice.Engine, choice.Voice));
        Assert.Null(choice.Rate);
        Assert.Null(choice.Style);
    }

    [Fact]
    public void A_language_with_no_voice_and_none_named_is_refused()
    {
        var render = Render(new VoiceChoice("azure", "pl-PL-AgnieszkaNeural"));

        Assert.Contains("No voice to sample for 'de'", Assert.Throws<RenderException>(() => Voices.Choice(render, Language.Parse("de"), null, null, null)).Message, StringComparison.Ordinal);
        Assert.Throws<RenderException>(() => Voices.Choice(render, Language.Parse("pl"), engine: "piper", voice: null, rate: null));
    }

    /// <summary>
    /// Why: a program engine would ignore the rate, and the sample would sound like something the
    /// setting never changed.
    /// </summary>
    [Fact]
    public void A_rate_for_a_program_engine_is_refused()
    {
        var render = Render(new VoiceChoice("piper", "pl_PL-gosia-medium"));

        var thrown = Assert.Throws<RenderException>(() => Voices.Choice(render, Language.Parse("pl"), null, null, rate: "+5%"));

        Assert.Contains("--rate", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: describe's JSON is read by scripts on every system and by people: indented, the letters of
    /// every language left as they are, and the same line endings everywhere.
    /// </summary>
    [Fact]
    public void Describes_as_indented_json_with_letters_as_they_are_and_plain_line_feeds()
    {
        var text = Describe.ToText(new JsonObject { ["title"] = "Zażółć <gęślą>", ["n"] = 1 });

        Assert.Contains("\"title\": \"Zażółć <gęślą>\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
        Assert.Contains("\n  \"n\": 1", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_summary_names_each_film_where_it_will_be_and_that_it_is_not_rendered_yet()
    {
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), """{ "languages": ["en", "pl"] }""");
        var config = ProjectConfig.Load(_root);
        var workspace = new Workspace(_root, config, ProjectPaths.For(_root, config), null, null);
        var story = StoryReader.Read(typeof(Chaptered));
        var described = Describe.Build(
            workspace,
            [new DescribedStory(StepsFile.ToDocument(story), nameof(Chaptered), typeof(Chaptered).FullName)],
            [new StoryPlace(story.Slug, story.Order, story.Line)],
            story: null,
            language: null);
        using var output = new StringWriter();

        Describe.Summary(described, output);

        var said = output.ToString();
        Assert.Contains($"project    {_root}", said, StringComparison.Ordinal);
        Assert.Contains("chaptered", said, StringComparison.Ordinal);
        Assert.Contains("3 steps", said, StringComparison.Ordinal);
        Assert.Contains("(not rendered yet)", said, StringComparison.Ordinal);
        Assert.Contains("  pl   ", said, StringComparison.Ordinal);
    }

    [Fact]
    public void A_summary_of_no_stories_says_so()
    {
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), """{ "languages": ["en"] }""");
        var config = ProjectConfig.Load(_root);
        var workspace = new Workspace(_root, config, ProjectPaths.For(_root, config), null, null);
        using var output = new StringWriter();

        Describe.Summary(Describe.Build(workspace, [], [], story: null, language: null), output);

        Assert.Contains("No stories.", output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the release names a folder that is emptied before the film is written. Anything but a
    /// plain name is refused before the project is even looked for.
    /// </summary>
    [Theory]
    [InlineData(" ", "Say which release")]
    [InlineData("../2.4", "is not a release")]
    [InlineData("2.4/..", "is not a release")]
    public async Task A_release_that_is_not_a_plain_name_is_refused_first(string version, string said)
    {
        var thrown = await Assert.ThrowsAsync<RenderException>(() => WhatsNew.RunContractAsync(_root, version, null, render: false));

        Assert.Contains(said, thrown.Message, StringComparison.Ordinal);
    }

    private static RenderConfig Render(VoiceChoice voice) => new()
    {
        Languages = [Language.Parse("pl")],
        Voices = new Dictionary<Language, VoiceChoice> { [Language.Parse("pl")] = voice },
    };
}

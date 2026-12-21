using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// What the film is about: <c>[CuelineDescription]</c> for the language, else
/// <c>[CuelineStory(Description)]</c> — carried in <c>steps.json</c> for the cut, which falls back to the
/// first paragraph of the narration, and shown by <c>cueline describe</c>.
/// </summary>
public sealed class StoryDescriptionTests : IDisposable
{
    private readonly TempFolder root = new();

    [CuelineStory(Description = "  Jak dodać klienta.  ")]
    [CuelineDescription("EN ", "How to add a customer.")]
    private sealed class DescribedPerLanguage
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("pl", "Klienci").Chapter("en", "Customers").Chapter("de", "Kunden")
                .Cue("pl", "Jeden.").Cue("en", "One.").Cue("de", "Eins."),
        ];
    }

    private sealed class Undescribed
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.").Cue("pl", "Jeden.")];
    }

    [CuelineDescription("pl", "Jak dodać klienta.")]
    [CuelineDescription("PL", "Dodawanie klienta.")]
    private sealed class DescribedTwiceInOneLanguage
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("pl", "Jeden.")];
    }

    [CuelineDescription("english", "How to add a customer.")]
    private sealed class DescribedInNoLanguage
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.")];
    }

    [CuelineDescription("PL", " Jak dodać klienta. ")]
    [CuelineDescription("en", "How to add a customer.")]
    private sealed class HowToAddACustomer
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.").Cue("pl", "Jeden.")];
    }

    /// <summary>
    /// Why: one description for every language is right only when it is written in a language every film
    /// shares; [CuelineDescription] gives a language its own, which wins there and nowhere else. Its tag
    /// is read as every tag is, and the text is trimmed.
    /// </summary>
    [Fact]
    public void A_description_for_one_language_wins_over_the_description_for_every_language()
    {
        var story = StoryReader.Read(typeof(DescribedPerLanguage));

        Assert.Equal("How to add a customer.", story.DescriptionFor("en"));
        Assert.Equal("Jak dodać klienta.", story.DescriptionFor("pl"));
        Assert.Equal("Jak dodać klienta.", story.DescriptionFor("de"));
        Assert.Equal(
            new Dictionary<string, string> { ["pl"] = "Jak dodać klienta.", ["en"] = "How to add a customer.", ["de"] = "Jak dodać klienta." },
            StepsFile.ToDocument(story).Descriptions);
    }

    /// <summary>
    /// Why: a story that declares no description leaves steps.json exactly as it was — the conformance
    /// cases hold every SDK to those bytes — and leaves the fallback to the cut, which reads the narration
    /// as the viewer does.
    /// </summary>
    [Fact]
    public void A_story_without_a_description_writes_none_into_steps_json()
    {
        var story = StoryReader.Read(typeof(Undescribed));

        Assert.Null(story.DescriptionFor("en"));
        Assert.Null(StepsFile.ToDocument(story).Descriptions);
        Assert.DoesNotContain("descriptions", StepsFile.ToJson(story), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a film has one description in a language, so declaring two is a mistake said when the story
    /// is read, naming both, rather than one of them quietly ending up under the video.
    /// </summary>
    [Fact]
    public void Two_descriptions_in_one_language_are_refused_when_the_story_is_read()
    {
        var error = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(DescribedTwiceInOneLanguage)));

        Assert.Contains("'pl' twice", error.Message, StringComparison.Ordinal);
        Assert.Contains("Dodawanie klienta.", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a description in something that is not a language would never reach a film; it stops the
    /// story when it is read, as a title in one does.
    /// </summary>
    [Fact]
    public void A_description_in_a_language_that_is_not_a_code_stops_the_story()
    {
        var error = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(DescribedInNoLanguage)));

        Assert.Contains("[CuelineDescription] in 'english'", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an empty description would be an empty file pasted under the video; the attribute refuses it
    /// where it is written.
    /// </summary>
    [Fact]
    public void An_empty_description_is_refused_by_the_attribute()
        => Assert.Throws<ArgumentException>(() => new CuelineDescriptionAttribute("en", "  "));

    /// <summary>
    /// Why: steps.json is the contract between the SDKs and the renderer, compared byte for byte; the same
    /// story with the same descriptions in TypeScript (packages/e2e/test/description.test.js) writes the
    /// same "descriptions", after every other key, in the order of the story's languages.
    /// </summary>
    [Fact]
    public void Steps_json_carries_the_descriptions_as_the_typescript_package_writes_them()
    {
        var json = StepsFile.ToJson(StoryReader.Read(typeof(HowToAddACustomer)));

        Assert.EndsWith(
            """
              ],
              "descriptions": {
                "en": "How to add a customer.",
                "pl": "Jak dodać klienta."
              }
            }
            """.ReplaceLineEndings("\n"),
            json.TrimEnd('\n'),
            StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: cueline describe is how a project's scripts and an agent learn about the films without
    /// rendering; it answers with the description every film gets — declared, or the narration standing
    /// in — and where the file beside the film is, and says it in the summary for a person.
    /// </summary>
    [Fact]
    public void Describe_shows_the_description_and_its_file()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """{ "languages": ["en", "pl"] }""");

        var config = ProjectConfig.Load(root);
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);
        var described = StoryReader.Read(typeof(HowToAddACustomer));
        var plain = StoryReader.Read(typeof(Undescribed));

        var answer = Describe.Build(
            workspace,
            [new DescribedStory(StepsFile.ToDocument(described), nameof(HowToAddACustomer), null),
             new DescribedStory(StepsFile.ToDocument(plain), nameof(Undescribed), null)],
            [new StoryPlace(described.Slug, 0, null), new StoryPlace(plain.Slug, 0, null)],
            story: null,
            language: null);

        var stories = answer["stories"]!.AsArray();
        var declared = stories.Single(s => s!["slug"]!.GetValue<string>() == described.Slug)!;
        var fallback = stories.Single(s => s!["slug"]!.GetValue<string>() == plain.Slug)!;

        Assert.Equal("Jak dodać klienta.", declared["descriptions"]!["pl"]!.GetValue<string>());
        Assert.Equal("One.", fallback["descriptions"]!["en"]!.GetValue<string>());

        var file = declared["files"]!["en"]!;
        Assert.EndsWith("how-to-add-a-customer-en.description.txt", file["description"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.False(file["exists"]!["description"]!.GetValue<bool>());

        var summary = new StringWriter();
        Describe.Summary(answer, summary);

        Assert.Contains("       How to add a customer.", summary.ToString(), StringComparison.Ordinal);
    }

    public void Dispose() => root.Dispose();
}

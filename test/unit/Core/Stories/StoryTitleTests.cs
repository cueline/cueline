using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// The film's title: <c>[CuelineTitle]</c> for the language, else <c>[CuelineStory(Title)]</c>, else the
/// first chapter in that language, else the slug — and every film's title comes from there: the title
/// card, <c>steps.json</c>, <c>cueline describe</c>, the manifest and the index.
/// </summary>
public sealed class StoryTitleTests : IDisposable
{
    private readonly TempFolder root = new();

    [CuelineStory(Title = "Jak dodać klienta")]
    private sealed class TitledWithChapters
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("pl", "Przejście do listy klientów").Chapter("en", "Going to the customer list")
                .Cue("pl", "Jeden.").Cue("en", "One."),
        ];
    }

    [CuelineStory(Title = "Jak dodać klienta")]
    [CuelineTitle("EN ", "How to add a customer")]
    private sealed class TitledPerLanguage
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("pl", "Przejście do listy klientów").Chapter("en", "Going to the customer list")
                .Cue("pl", "Jeden.").Cue("en", "One."),
        ];
    }

    [CuelineStory(Slug = "no-chapters", Title = "Jak dodać klienta")]
    private sealed class TitledWithoutChapters
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("pl", "Jeden.").Cue("en", "One.")];
    }

    [CuelineTitle("pl", "Jak dodać klienta")]
    [CuelineTitle("PL", "Dodawanie klienta")]
    private sealed class TitledTwiceInOneLanguage
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("pl", "Jeden.")];
    }

    /// <summary>
    /// Why: a consuming project's film declared [CuelineStory(Title = "Jak dodać klienta")] and opened
    /// with the chapter "Przejście do listy klientów", and the chapter ended up as the film's title on
    /// the card, in describe and in the index. A declared title names the whole film; the chapter names
    /// its first part, and stays a chapter.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_declared_title_wins_over_the_first_chapter()
    {
        var story = StoryReader.Read(typeof(TitledWithChapters));
        var steps = StepsFile.ToDocument(story);

        Assert.Equal("Jak dodać klienta", story.TitleFor("pl"));
        Assert.Equal("Jak dodać klienta", story.TitleFor("en"));
        Assert.Equal("Jak dodać klienta", steps.Titles["pl"]);
        Assert.Equal("Przejście do listy klientów", story.Steps[0].Step.ChapterFor("pl"));
    }

    /// <summary>
    /// Why: one title for every language is right only when the film keeps its name in translation;
    /// [CuelineTitle] gives a language its own, which wins over [CuelineStory(Title)] there and nowhere
    /// else. Its language tag is read as every tag is — trimmed, lower-cased.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_title_for_one_language_wins_over_the_title_for_every_language()
    {
        var story = StoryReader.Read(typeof(TitledPerLanguage));

        Assert.Equal("How to add a customer", story.TitleFor("en"));
        Assert.Equal("Jak dodać klienta", story.TitleFor("pl"));
        Assert.Equal(
            new Dictionary<string, string> { ["pl"] = "Jak dodać klienta", ["en"] = "How to add a customer" },
            StepsFile.ToDocument(story).Titles);
    }

    /// <summary>
    /// Why: a film has one title in a language, so declaring two is a mistake said when the story is
    /// read, naming both, rather than one of them quietly winning on the title card.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Two_titles_in_one_language_are_refused_when_the_story_is_read()
    {
        var error = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(TitledTwiceInOneLanguage)));

        Assert.Contains("'pl' twice", error.Message, StringComparison.Ordinal);
        Assert.Contains("Dodawanie klienta", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a story that opens no chapter still has a title in every language it speaks — the declared
    /// one — in steps.json and in what cueline describe answers, which a project's scripts read to list
    /// its films; an empty "titles" there leaves a film without a name.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_without_chapters_has_its_declared_title_in_every_language_in_describe()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """{ "languages": ["pl", "en"] }""");

        var story = StoryReader.Read(typeof(TitledWithoutChapters));
        var config = ProjectConfig.Load(root);
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);

        var described = Describe.Build(
            workspace,
            [new DescribedStory(StepsFile.ToDocument(story), nameof(TitledWithoutChapters), null)],
            [new StoryPlace(story.Slug, story.Order, story.Line)],
            story: null,
            language: null);

        var titles = described["stories"]![0]!["titles"]!.AsObject();

        Assert.Equal(["pl", "en"], titles.Select(t => t.Key));
        Assert.All(titles, t => Assert.Equal("Jak dodać klienta", t.Value!.GetValue<string>()));
    }

    public void Dispose() => root.Dispose();
}

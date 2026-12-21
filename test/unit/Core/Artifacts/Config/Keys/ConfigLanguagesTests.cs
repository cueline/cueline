using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// Every language Cueline reads — cueline.json, a lexicon file, a story's cues and titles, a film's
/// name on disk — under the one BCP 47 rule, so a language is one string wherever a run compares it.
/// </summary>
public sealed class ConfigLanguagesTests : IDisposable
{
    private readonly TempFolder root = new();

    public ConfigLanguagesTests() => Directory.CreateDirectory(root);

    public void Dispose() => root.Dispose();

    /// <summary>
    /// Why: cueline.json may spell a language any way; read, every language in it — the list and every
    /// key that is a language — is in its canonical form, each once, and "default" stays a key of its own.
    /// </summary>
    [Fact]
    public void Reads_every_language_in_its_canonical_form()
    {
        var config = Load("""
            {
              "languages": ["pt_br", "PT-BR", "EN"],
              "voices": { "pt_br": { "engine": "piper", "voice": "v" }, "EN": { "engine": "piper", "voice": "w" } },
              "lexicon": { "pt-br": { "Zorbic": "Zorbik" } },
              "cast": { "client": { "pt-br": { "engine": "azure", "voice": "x" } } },
              "pronounce": { "app": { "default": "Zorbic", "PT_BR": "Zorbik" } },
              "look": {
                "bumper": { "text": { "pt-br": "a" } },
                "outro": { "text": { "pt-br": "b" } },
                "agenda": { "heading": { "pt-br": "c" }, "whatsNew": { "pt-br": "d" } },
                "watermark": { "file": "m.png", "notice": { "pt-br": "e" } },
                "opening": { "card": { "text": { "pt-br": "f" } } },
                "closing": { "card": { "text": { "pt-br": "g" } } }
              },
              "index": { "title": { "pt-br": "h" }, "intro": { "pt-br": "i" }, "extra": [ { "title": { "pt-br": "j" }, "folder": "x" } ] }
            }
            """);

        Assert.Equal(["pt-BR", "en"], config.Languages);
        Assert.Equal(["en", "pt-BR"], config.Voices.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Zorbik", config.Lexicon["pt-BR"]["Zorbic"].Say);
        Assert.True(config.Cast["client"].ContainsKey("pt-BR"));
        Assert.Equal(["default", "pt-BR"], config.Pronounce["app"].Keys.Order(StringComparer.Ordinal));
        Assert.Equal("a", config.Look.Bumper!.Text["pt-BR"]);
        Assert.Equal("b", config.Look.Outro!.Text["pt-BR"]);
        Assert.Equal("c", config.Look.Agenda.Heading["pt-BR"]);
        Assert.Equal("d", config.Look.Agenda.WhatsNew["pt-BR"]);
        Assert.Equal("e", config.Look.Watermark!.Notice["pt-BR"]);
        Assert.Equal("f", config.Look.Opening!.Card!.Text["pt-BR"]);
        Assert.Equal("g", config.Look.Closing!.Card!.Text["pt-BR"]);
        Assert.Equal("h", config.Index.Title["pt-BR"]);
        Assert.Equal("i", config.Index.Intro["pt-BR"]);
        Assert.Equal("j", Assert.Single(config.Index.Extra).Title["pt-BR"]);
    }

    /// <summary>Why: a file already written in canonical form reads exactly as it is written.</summary>
    [Fact]
    public void Leaves_canonical_languages_as_they_are()
    {
        var config = Load("""{ "languages": ["en", "pl", "en-GB"], "voices": { "en-GB": { "engine": "piper", "voice": "v" } } }""");

        Assert.Equal(["en", "pl", "en-GB"], config.Languages);
        Assert.Equal(["en-GB"], config.Voices.Keys);
    }

    /// <summary>
    /// Why: a language that is not a language code stops the run with the key it is under, and only
    /// that — no other value of the file goes into the message.
    /// </summary>
    [Theory]
    [InlineData("""{ "languages": ["en", "english"], "url": "https://secret.example" }""", "\"languages\" in cueline.json lists 'english', which is not a language code")]
    [InlineData("""{ "voices": { "en GB": { "engine": "piper", "voice": "secret" } } }""", "\"voices\" in cueline.json has the key 'en GB', which is not a language code")]
    [InlineData("""{ "look": { "outro": { "text": { "x": "secret" } } } }""", "\"look.outro.text\" in cueline.json has the key 'x'")]
    [InlineData("""{ "voices": { "pt-br": { "engine": "piper", "voice": "secret" }, "pt-BR": { "engine": "piper", "voice": "secret" } } }""", "\"voices\" in cueline.json names one language twice")]
    public void Refuses_what_is_not_a_language_naming_the_key(string json, string message)
    {
        var error = Assert.Throws<ProjectConfigException>(() => Load(json));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a line or a variant laid over the file is read by the same rule as the file itself.</summary>
    [Fact]
    public void A_line_is_read_by_the_same_rule()
    {
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """{ "languages": ["en"], "lines": { "br": { "languages": ["pt_br"] } } }""");

        Assert.Equal(["pt-BR"], ProjectConfig.LoadFor(root, new ConfigScope(Line: "br")).Languages);
    }

    /// <summary>Why: a lexicon file kept outside the project names its languages by the same rule.</summary>
    [Fact]
    public void A_lexicon_file_is_read_by_the_same_rule()
    {
        File.WriteAllText(Path.Combine(root, "words.json"), """{ "PT_br": { "Zorbic": "Zorbik" } }""");
        var config = Load("""{ "languages": ["pt-BR"], "lexiconFiles": ["words.json"] }""");

        Assert.Equal(["pt-BR"], LexiconFiles.Merge(config, root).Keys);
    }

    /// <summary>
    /// Why: a story's cues, chapters and titles name a language the way cueline.json is read, so
    /// <c>.Cue("pt_br", ...)</c> is the film of <c>"languages": ["pt-BR"]</c>; a typo stays as written,
    /// lower-cased, for the renderer to refuse against the project's languages.
    /// </summary>
    [Fact]
    public void A_story_names_its_languages_in_canonical_form()
    {
        var step = Step.Still().Cue("pt_br", "Olá.").Chapter("PT-BR", "Início").Cue("Klingon", "Qapla'.");

        Assert.Equal(["pt-BR", "klingon"], step.Languages);
        Assert.Equal(["Olá."], step.CuesFor("pt-br"));
        Assert.Equal("pt-BR", new CuelineTitleAttribute(" pt_BR ", "Título").Language);
    }

    /// <summary>
    /// Why: a language a story names that is not a language code stops the story as it is read — before
    /// anything is recorded — with the story, the step, the code and how to write it.
    /// </summary>
    [Fact]
    public void A_story_with_a_wrong_language_stops_as_it_is_read()
    {
        var cue = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(SaysKlingon)));
        var title = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(TitledInKlingon)));

        Assert.Equal(
            "Step 2 of 'says-klingon' speaks in 'klingon', which is not a language code. Write a BCP 47 code such as " +
            "\"en\", \"pl\" or \"en-GB\" in Step.Cue(...) and Step.Chapter(...).",
            cue.Message);
        Assert.Contains("'titled-in-klingon' has a [CuelineTitle] in 'klingon', which is not a language code", title.Message, StringComparison.Ordinal);
    }

    [CuelineStory(Slug = "says-klingon")]
    private sealed class SaysKlingon
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One."), Step.Still().Chapter("Klingon", "Two")];
    }

    [CuelineStory(Slug = "titled-in-klingon")]
    [CuelineTitle("Klingon", "Qapla'")]
    private sealed class TitledInKlingon
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.")];
    }

    /// <summary>
    /// Why: a film cut before languages were canonical is on disk as "-pt-br"; the film of "pt-BR" is
    /// the same film, so it is found — and replaced — under its old name, in any case.
    /// </summary>
    [Fact]
    public void Finds_a_film_named_in_another_case()
    {
        var paths = ProjectPaths.Defaults(root);
        var folder = Path.Combine(paths.Films, "a-story", "pt-br");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "a-story-pt-br.mp4"), "film");

        var found = Assert.Single(FilmFiles.Existing(paths, null, StorySlug.Parse("a-story"), Language.Parse("pt-BR")));

        Assert.Equal("a-story-pt-br", found.Name);
    }

    private ProjectConfig Load(string json)
    {
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);

        return ProjectConfig.Load(root);
    }
}

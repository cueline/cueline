using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// <c>cueline describe</c>: what a project's own scripts ask instead of working out Cueline's layout
/// themselves — every film, where its files are, what it says and the settings it is made with.
/// </summary>
public sealed class DescribeTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    [CuelineStory(Slug = "first", Order = 1)]
    private sealed class First
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Start").Chapter("pl", "Początek").Cue("en", "One.", "Two.").Cue("pl", "Jeden."),
            Step.Still().Cue("en", "Three.").Cue("pl", "Trzy."),
        ];
    }

    [CuelineStory(Slug = "second", Order = 2)]
    private sealed class Second
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Four.").Cue("pl", "Cztery.")];
    }

    [CuelineStory(Slug = "admin", Order = 1, Line = "admin")]
    [CuelineSetting("paragraphPauseMs", "250")]
    [CuelineMeta("category", "company")]
    private sealed class Admin
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Five.")];
    }

    /// <summary>
    /// Why: a project's scripts read this answer instead of Cueline's layout or its working files, so
    /// its shape is a contract: the resolved settings with absolute folders and each line's own, and per
    /// story its line, number, titles, meta, settings, every numbered step with its chapter, narration
    /// and frames, and its film and subtitles — all absolute, whether rendered yet or not, with whether
    /// each is there. Stories come by order, then slug; numbers are counted per line.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Describes_every_film_with_absolute_paths_and_the_settings_it_is_made_with()
    {
        Write("""
            {
              "languages": ["en", "pl"],
              "paragraphPauseMs": 400,
              "lines": { "admin": { "paragraphPauseMs": 300 } },
              "project": { "owner": "docs", "deep": { "list": [1, "a", null] } }
            }
            """);

        var described = Build(story: null, language: null);
        var config = described["config"]!;
        var films = Path.Combine(root, "artifacts", "films");

        Assert.Equal(root, config["paths"]!["root"]!.GetValue<string>());
        Assert.Equal(films, config["paths"]!["films"]!.GetValue<string>());
        Assert.Equal(FilmFiles.DefaultPattern, config["paths"]!["film"]!.GetValue<string>());
        Assert.True(Path.IsPathRooted(config["paths"]!["cache"]!.GetValue<string>()));
        Assert.Equal(400, config["paragraphPauseMs"]!.GetValue<int>());
        Assert.Equal(300, config["lines"]!["admin"]!["paragraphPauseMs"]!.GetValue<int>());
        Assert.Null(config["lines"]!["admin"]!["lines"]);
        Assert.Equal("""{"owner":"docs","deep":{"list":[1,"a",null]}}""", config["project"]!.ToJsonString());

        var stories = described["stories"]!.AsArray();

        Assert.Equal(["admin", "first", "second"], stories.Select(s => s!["slug"]!.GetValue<string>()));

        var admin = stories[0]!;

        Assert.Equal("admin", admin["line"]!.GetValue<string>());
        Assert.Equal("01", admin["number"]!.GetValue<string>());
        Assert.Equal("company", admin["meta"]!["category"]!.GetValue<string>());
        Assert.Equal("250", admin["settings"]!["paragraphPauseMs"]!.GetValue<string>());
        Assert.Equal("Admin", admin["class"]!.GetValue<string>());

        var first = stories[1]!;

        Assert.Null(first["line"]);
        Assert.Equal("01", first["number"]!.GetValue<string>());
        Assert.Equal("02", stories[2]!["number"]!.GetValue<string>());
        Assert.Equal(1, first["order"]!.GetValue<int>());
        Assert.Equal(["en", "pl"], first["languages"]!.AsArray().Select(l => l!.GetValue<string>()));
        Assert.Equal(["en", "pl"], first["titles"]!.AsObject().Select(t => t.Key));
        Assert.Empty(first["settings"]!.AsObject());

        var step = first["steps"]![0]!;

        Assert.Equal(2, first["steps"]!.AsArray().Count);
        Assert.Equal(1, step["n"]!.GetValue<int>());
        Assert.Equal("Początek", step["chapter"]!["pl"]!.GetValue<string>());
        Assert.Equal("One.\n\nTwo.", step["narration"]!["en"]!.GetValue<string>());
        Assert.Null(first["steps"]![1]!["chapter"]!["en"]);

        var folder = Path.Combine(films, "first", "en");

        Assert.Equal(Path.Combine(folder, "frames", "step-01.png"), step["frames"]!["en"]!["screen"]!.GetValue<string>());
        Assert.Equal(Path.Combine(folder, "frames", "step-01-control.png"), step["frames"]!["en"]!["control"]!.GetValue<string>());

        var file = first["files"]!["en"]!;

        Assert.Equal(Path.Combine(folder, "first-en.mp4"), file["film"]!.GetValue<string>());
        Assert.Equal(Path.Combine(folder, "first-en.vtt"), file["vtt"]!.GetValue<string>());
        Assert.False(file["exists"]!["film"]!.GetValue<bool>());

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "first-en.mp4"), "film");

        Assert.True(Build(story: "first", language: "en")["stories"]![0]!["files"]!["en"]!["exists"]!["film"]!.GetValue<bool>());
    }

    /// <summary>
    /// Why: --story and --lang only leave things out — the answer keeps its shape, the config included —
    /// and a story or a language nobody films is said to be so rather than answered with nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_story_and_a_language_only_filter_the_answer()
    {
        Write("""{ "languages": ["en", "pl"], "lines": { "admin": {} } }""");

        var described = Build(story: "second", language: "pl");
        var second = Assert.Single(described["stories"]!.AsArray())!;

        Assert.NotNull(described["config"]);
        Assert.Equal("second", second["slug"]!.GetValue<string>());
        Assert.Equal(["pl"], second["languages"]!.AsArray().Select(l => l!.GetValue<string>()));
        Assert.Equal(["pl"], second["titles"]!.AsObject().Select(t => t.Key));
        Assert.Equal(["pl"], second["files"]!.AsObject().Select(f => f.Key));
        Assert.Equal(["pl"], second["steps"]![0]!["frames"]!.AsObject().Select(f => f.Key));
        Assert.Equal("Cztery.", second["steps"]![0]!["narration"]!["pl"]!.GetValue<string>());

        Assert.Equal(2, Build(story: null, language: "pl")["stories"]!.AsArray().Count);
        Assert.Contains("'de'", Assert.Throws<CuelineException>(() => Build(story: null, language: "de")).Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: films named by "paths.film" — several in one folder, numbered — are found where the cut
    /// puts them, and their frames in a folder named after the film so films sharing a folder never
    /// share frames; a variant that moves its cut is found where the variant says.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Films_named_by_a_pattern_and_their_variants_are_found_where_they_go()
    {
        Write("""
            {
              "languages": ["en"],
              "lines": { "admin": {} },
              "paths": { "film": "{lang}/{number}-{slug}" },
              "variants": { "short": { "paths": { "film": "short/{lang}/{slug}" } } }
            }
            """);

        var second = Build(story: "second", language: "en")["stories"]![0]!;
        var films = Path.Combine(root, "artifacts", "films");

        Assert.Equal(Path.Combine(films, "en", "02-second.mp4"), second["files"]!["en"]!["film"]!.GetValue<string>());
        Assert.Equal(
            Path.Combine(films, "en", "02-second.frames", "step-01.png"),
            second["steps"]![0]!["frames"]!["en"]!["screen"]!.GetValue<string>());
        Assert.Equal(Path.Combine(films, "short", "en", "second.mp4"), second["files"]!["en"]!["variants"]!["short"]!.GetValue<string>());
        Assert.False(second["files"]!["en"]!["exists"]!["variants"]!["short"]!.GetValue<bool>());
    }

    /// <summary>
    /// Why: "project" is the project's own, in any shape, never read by Cueline — so neither the
    /// schema check nor doctor may call anything inside it a typo, and describe hands it back exactly
    /// as written (null when there is none, so the shape stays the same).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_project_section_is_passed_through_and_never_checked()
    {
        const string written = """
            {
              "languages": ["en"],
              "lines": { "admin": {} },
              "project": { "Owner": "docs", "higlight": true, "nested": { "anything": [ { "at": "all" } ] } }
            }
            """;

        Assert.Empty(Doctor.UnknownSettings(written));
        Assert.Empty(ConfigSchema.UnknownKeys(written));

        Write(written);

        Assert.Equal(
            """{"Owner":"docs","higlight":true,"nested":{"anything":[{"at":"all"}]}}""",
            Build(story: null, language: null)["config"]!["project"]!.ToJsonString());

        Write("""{ "languages": ["en"], "lines": { "admin": {} } }""");

        var config = Build(story: null, language: null)["config"]!.AsObject();

        Assert.True(config.ContainsKey("project"));
        Assert.Null(config["project"]);
    }

    /// <summary>
    /// Why: a misspelt option would otherwise be taken for the assembly or ignored, and the answer
    /// would describe something other than what was asked.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task An_option_describe_does_not_take_is_refused()
    {
        var refused = await Assert.ThrowsAsync<CuelineException>(
            () => Describe.RunAsync(["--json", "--languages", "en"], root, TextWriter.Null));

        Assert.Contains("--languages", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: found by rendering a real project end to end. A story that leaves out a meta name its
    /// line declares a default for was described without it, while its film's manifest and the index
    /// had the default — a script asking describe saw a different story from the one the index shows.
    /// The stories reach describe as written (from the assembly, or from steps.json the tests wrote),
    /// so describe fills in the defaults of each story's own line itself.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Meta_defaults_of_the_storys_line_are_filled_in()
    {
        Write("""
            {
              "languages": ["en", "pl"],
              "meta": { "audience": { "default": "staff" }, "category": {} },
              "lines": { "admin": { "meta": { "audience": { "default": "admins" } } } }
            }
            """);

        var stories = Build(story: null, language: null)["stories"]!.AsArray();
        var admin = stories.Single(s => s!["slug"]!.GetValue<string>() == "admin")!;
        var first = stories.Single(s => s!["slug"]!.GetValue<string>() == "first")!;

        Assert.Equal("staff", first["meta"]!["audience"]!.GetValue<string>());
        Assert.Equal("admins", admin["meta"]!["audience"]!.GetValue<string>());
        Assert.Equal("company", admin["meta"]!["category"]!.GetValue<string>());
    }

    /// <summary>
    /// Why: a project that prepares something costly before each run (an account, data made by paid
    /// models) needs to know whether the next render will play the story unfilmed again to measure
    /// it. It asks describe rather than reading actions.json in the working folder: "stale" is true
    /// exactly when the render would measure again — never measured, or the story changed since.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Says_whether_the_storys_measurements_are_still_good()
    {
        Write("""{ "languages": ["en", "pl"] }""");

        JsonNode Measure() => Build(story: "second", language: null)["stories"]![0]!["measure"]!;

        Assert.False(Measure()["exists"]!.GetValue<bool>());
        Assert.True(Measure()["stale"]!.GetValue<bool>());

        // Measured as the render measures: keyed by the steps.json the story makes now.
        var config = ProjectConfig.Load(root);
        var folder = new Workspace(root, config, ProjectPaths.For(root, config), null, null).ArtifactsFor("second");
        StepsFile.Write(StoryReader.Read(typeof(Second)), folder);
        Json.Write(new ActionsDocument(Json.FormatVersion, ActionsFile.Fingerprint(folder), new Dictionary<string, int> { ["1"] = 800 }), folder, ActionsFile.FileName);

        var fresh = Measure();
        Assert.True(fresh["exists"]!.GetValue<bool>());
        Assert.False(fresh["stale"]!.GetValue<bool>());
        Assert.Null(fresh["reason"]);
        Assert.Equal(Path.Combine(folder, ActionsFile.FileName), fresh["path"]!.GetValue<string>());
        Assert.NotNull(fresh["at"]);

        // A story changed after it was measured is measured again.
        Json.Write(new ActionsDocument(Json.FormatVersion, "an-older-story", new Dictionary<string, int> { ["1"] = 800 }), folder, ActionsFile.FileName);

        Assert.True(Measure()["stale"]!.GetValue<bool>());
        Assert.Equal("the story changed since it was measured", Measure()["reason"]!.GetValue<string>());
    }

    private JsonObject Build(string? story, string? language)
    {
        var config = ProjectConfig.Load(root);
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);
        var read = new[] { typeof(First), typeof(Second), typeof(Admin) }
            .Select(type => (Type: type, Story: StoryReader.Read(type)))
            .ToList();

        return Describe.Build(
            workspace,
            [.. read.Select(r => new DescribedStory(StepsFile.ToDocument(r.Story), r.Type.Name, r.Type.FullName))],
            [.. read.Select(r => new StoryPlace(r.Story.Slug, r.Story.Order, r.Story.Line))],
            story,
            language);
    }

    private void Write(string json)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }
}

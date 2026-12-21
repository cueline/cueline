using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// What the review of the layered <c>cueline.json</c> found: the listing run a cut paid for nothing,
/// film names one story could take from another, variants lost to a re-cut, settings a line moved and
/// the cut did not follow, and pages and indexes that broke on input they should have survived.
/// </summary>
public sealed class SingleSourceReviewTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-review-" + Guid.NewGuid().ToString("N"));

    // --- the place in the line --------------------------------------------------------------------

    /// <summary>
    /// Why: for a project whose tests list the stories, counting the line costs a listing run — its
    /// whole test command. A cut must pay it only when the number is used: the film's name has
    /// {number}, a composed card shows "number", or the card's own page has {number}. A card that shows
    /// no number must cost nothing, and a failing listing must not break such a cut.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_contract_cut_lists_the_stories_only_when_a_number_is_shown()
    {
        Directory.CreateDirectory(root);
        var plain = Config("""{ "test": { "command": "a-command-that-must-never-run" }, "look": { "bumper": { "seconds": 2 } } }""");
        var workspace = new Workspace(root, plain, ProjectPaths.For(root, plain), null, null);

        Assert.False(Cut.ShowsNumber(plain.Look, BrandStyle.Default, workspace.Paths));
        Assert.Equal((null, null), await Cut.PlaceInLineAsync(workspace, "a", plain, null, BrandStyle.Default, workspace.Paths));

        var shown = Config("""{ "look": { "bumper": { "seconds": 2, "show": ["number", "title"] } } }""");
        Assert.True(Cut.ShowsNumber(shown.Look, BrandStyle.Default, workspace.Paths));

        File.WriteAllText(Path.Combine(root, "card.html"), "<p>{number} {title}</p>");
        File.WriteAllText(Path.Combine(root, "plain.html"), "<p>{title}</p>");
        Assert.True(Cut.ShowsNumber(Config("""{ "look": { "outro": { "seconds": 2, "page": "card.html" } } }""").Look, BrandStyle.Default, workspace.Paths));
        Assert.False(Cut.ShowsNumber(Config("""{ "look": { "outro": { "seconds": 2, "page": "plain.html" } } }""").Look, BrandStyle.Default, workspace.Paths));

        // A card that is not shown shows nothing, whatever it would say.
        Assert.False(Cut.ShowsNumber(Config("""{ "look": { "bumper": { "seconds": 0, "show": ["number"] } } }""").Look, BrandStyle.Default, workspace.Paths));
    }

    /// <summary>
    /// Why: a listing run is the project's whole test command, so one command asks for it once,
    /// however many times the stories are needed (the film's number, the card, the neighbours) — and
    /// the place it gives is what the cards and the manifest show: the number the film's name has
    /// when it has one, else the story's place in its line, counted from the listing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_stories_are_listed_once_per_command_and_give_the_place_in_the_line()
    {
        var workspace = Listing("""{ "cueline": "0.1", "stories": [ { "slug": "a", "order": 50 }, { "slug": "b", "order": 20 } ] }""");
        var config = Config("""{ "look": { "bumper": { "seconds": 2, "show": ["number", "title"] } } }""");

        var (position, stories) = await Cut.PlaceInLineAsync(workspace, "a", config, null, BrandStyle.Default, workspace.Paths);
        Assert.Equal("02", position);
        Assert.Equal(["a", "b"], stories!.Select(s => s.Slug));

        Assert.Equal("07", (await Cut.PlaceInLineAsync(workspace, "a", config, "07", BrandStyle.Default, workspace.Paths)).Position);
        await workspace.StoriesAsync();

        Assert.Single(File.ReadAllLines(Path.Combine(root, "listings.txt")), l => l.Trim().Length > 0);
    }

    // --- film names -------------------------------------------------------------------------------

    /// <summary>
    /// Why: a slug may end in digits ("intro-2"), so a pattern with {number} right after {slug} names
    /// films one story could take for another's — refused. {number} before the slug, the agreed
    /// "{number}-{slug}-{lang}", stays allowed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_number_right_after_the_slug_is_refused()
    {
        foreach (var pattern in new[] { "{slug}-{number}-{lang}", "{lang}/{slug}{number}", "{slug}-{number}/{lang}/{slug}-{lang}" })
        {
            var refused = Assert.Throws<ProjectConfigException>(() => FilmFiles.Check(pattern));
            Assert.Contains("{number}-{slug}-{lang}", refused.Message, StringComparison.Ordinal);
        }

        FilmFiles.Check("{number}-{slug}-{lang}");
        FilmFiles.Check("{number}-{slug}/{lang}/{slug}-{lang}");
        FilmFiles.Check("{slug}/{lang}/{number}-{lang}");
    }

    /// <summary>
    /// Why: a film's files are told apart by what follows the first '.' after its name, so a slug with a
    /// '.' ("intro.v2") would have its files taken for "intro"'s. It is refused with a clear message, in
    /// the story's attribute and wherever a film is named.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_slug_with_a_dot_is_refused()
    {
        Assert.Null(StorySlug.Problem("intro-2"));
        Assert.Contains("\"intro-v2\"", StorySlug.Problem("intro.v2"), StringComparison.Ordinal);

        Assert.Throws<ProjectConfigException>(() => FilmFiles.For(ProjectPaths.Defaults(root), null, StorySlug.Parse("intro.v2"), Language.Parse("en"), null));

        var refused = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(Dotted)));
        Assert.Contains("'.'", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: with "{number}-{slug}-{lang}", story "intro"'s files under any number look like story
    /// "2-intro"'s unnumbered ones. When the cut knows the project's stories, a file or folder that is
    /// exactly another story's name is never cleared or found as this film's.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_neighbours_film_is_never_taken_for_this_ones()
    {
        Directory.CreateDirectory(root);
        var paths = ProjectPaths.Defaults(root);
        Directory.CreateDirectory(paths.Films);

        foreach (var file in new[] { "05-intro-en.mp4", "05-intro-en.vtt", "2-intro-en.mp4", "2-intro-en.vtt" })
            File.WriteAllText(Path.Combine(paths.Films, file), file);

        var found = FilmFiles.Existing(paths, "{number}-{slug}-{lang}", StorySlug.Parse("intro"), Language.Parse("en"), others: ["2-intro"]);
        Assert.Equal(["05-intro-en"], found.Select(f => f.Name));

        FilmFiles.Clear(paths, "{number}-{slug}-{lang}", StorySlug.Parse("intro"), Language.Parse("en"), "06", others: ["2-intro"]);

        Assert.False(File.Exists(Path.Combine(paths.Films, "05-intro-en.mp4")));
        Assert.True(File.Exists(Path.Combine(paths.Films, "2-intro-en.mp4")));
        Assert.True(File.Exists(Path.Combine(paths.Films, "2-intro-en.vtt")));

        // The same in folders named with the number.
        const string folders = "{number}-{slug}/{lang}/{slug}-{lang}";
        Directory.CreateDirectory(Path.Combine(paths.Films, "2-intro", "en"));
        Directory.CreateDirectory(Path.Combine(paths.Films, "04-intro", "en"));
        File.WriteAllText(Path.Combine(paths.Films, "2-intro", "en", "2-intro-en.mp4"), "neighbour");

        FilmFiles.Clear(paths, folders, StorySlug.Parse("intro"), Language.Parse("en"), "05", others: ["2-intro"]);

        Assert.True(File.Exists(Path.Combine(paths.Films, "2-intro", "en", "2-intro-en.mp4")));
        Assert.False(Directory.Exists(Path.Combine(paths.Films, "04-intro")));
    }

    // --- variants ---------------------------------------------------------------------------------

    /// <summary>
    /// Why: cutting the film again never deletes its variants. In a folder of the film's own,
    /// everything else goes but &lt;film&gt;-&lt;variant&gt;.* of the variants declared; under an old
    /// number the film goes whole, its variants with it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Cutting_the_film_again_keeps_its_variants()
    {
        Directory.CreateDirectory(root);
        var paths = ProjectPaths.Defaults(root);
        const string pattern = "{slug}/{lang}/{number}-{slug}-{lang}";
        var folder = Path.Combine(paths.Films, "a", "en");

        Directory.CreateDirectory(Path.Combine(folder, "frames"));
        string[] kept = ["02-a-en-short.mp4", "02-a-en-short.vtt", "02-a-en-short.square.mp4", "02-a-en-short.film.json"];
        string[] cleared = ["02-a-en.mp4", "guide.md", "02-a-en-undeclared.mp4", "01-a-en.mp4", "01-a-en-short.mp4"];

        foreach (var file in kept.Concat(cleared))
            File.WriteAllText(Path.Combine(folder, file), file);

        var film = FilmFiles.Clear(paths, pattern, StorySlug.Parse("a"), Language.Parse("en"), "02", variants: ["short"]);

        Assert.Equal(new FilmFile(folder, "02-a-en"), film);
        Assert.All(kept, f => Assert.True(File.Exists(Path.Combine(folder, f)), f));
        Assert.All(cleared, f => Assert.False(File.Exists(Path.Combine(folder, f)), f));
        Assert.False(Directory.Exists(Path.Combine(folder, "frames")));

        // Under an old number, in a folder of its own, the variants go with the film.
        const string numbered = "{number}-{slug}/{lang}/{slug}-{lang}";
        var old = Path.Combine(paths.Films, "01-b", "en");
        Directory.CreateDirectory(old);
        File.WriteAllText(Path.Combine(old, "b-en.mp4"), "film");
        File.WriteAllText(Path.Combine(old, "b-en-short.mp4"), "variant");

        FilmFiles.Clear(paths, numbered, StorySlug.Parse("b"), Language.Parse("en"), "02", variants: ["short"]);

        Assert.False(Directory.Exists(Path.Combine(paths.Films, "01-b")));
    }

    /// <summary>
    /// Why: cutting a variant again takes every file of its earlier cut — versions in formats no
    /// longer asked for included — and nothing of the film's; and a variant's name cannot hold a '.',
    /// which would make its files look like another's.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_variant_clears_every_file_of_its_own_in_any_format()
    {
        Directory.CreateDirectory(root);
        string[] kept = ["a-en.mp4", "a-en.film.json", "a-en-short-cut.mp4", "a-en-shorter.mp4"];
        string[] cleared = ["a-en-short.mp4", "a-en-short.square.mp4", "a-en-short.vertical.mp4", "a-en-short.film.json"];

        foreach (var file in kept.Concat(cleared))
            File.WriteAllText(Path.Combine(root, file), file);

        Cut.ClearVariant(root, "a-en-short");

        Assert.All(kept, f => Assert.True(File.Exists(Path.Combine(root, f)), f));
        Assert.All(cleared, f => Assert.False(File.Exists(Path.Combine(root, f)), f));
        Assert.Throws<RenderException>(() => Cut.CheckVariantName("short.v2"));
    }

    // --- settings a line moves --------------------------------------------------------------------

    /// <summary>
    /// Why: a line may move "paths.assets". The cut must look for what the film is dressed with — here
    /// the music — where the story's own settings say, not in the project's assets folder.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_cut_finds_the_assets_where_the_storys_line_puts_them()
    {
        Directory.CreateDirectory(Path.Combine(root, "line-assets"));
        File.WriteAllText(Path.Combine(root, "line-assets", "song.mp3"), "music");
        var config = Config("""
            { "languages": ["en"], "lines": { "admin": { "paths": { "assets": "line-assets" }, "look": { "music": { "file": "song.mp3" } } } } }
            """);
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);
        var steps = new StepsDocument(
            Json.FormatVersion, "settings", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "Settings" }, [], Line: "admin");

        Json.Write(steps, workspace.ArtifactsFor("settings"), StepsFile.FileName);

        // Past the music, which is found, to the recording, which this story does not have.
        var stopped = await Assert.ThrowsAsync<RenderException>(() => Cut.CutAsync(workspace, "settings", null));
        Assert.Contains("timeline.json", stopped.Message, StringComparison.Ordinal);
    }

    // --- checks -----------------------------------------------------------------------------------

    /// <summary>
    /// Why: only a story with a place in its line (Order above 0) has a number to share; stories with
    /// no Order or a negative one may repeat it without a CUE021 error.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Stories_without_a_place_never_share_an_order()
    {
        Assert.Empty(StoryChecks.Orders([new OrderedStory("a", null, -1), new OrderedStory("b", null, -1), new OrderedStory("c", null, 0), new OrderedStory("d", null, 0)]));
        Assert.Single(StoryChecks.Orders([new OrderedStory("a", null, 3), new OrderedStory("b", null, 3)]));
    }

    /// <summary>
    /// Why: one story naming a line that is not in cueline.json must not make describe answer nothing:
    /// that story says why in its "problems", and every other story is described as always, with an
    /// empty "problems".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Describe_reports_a_story_in_an_unknown_line_and_goes_on()
    {
        Directory.CreateDirectory(root);
        var config = Config("""{ "languages": ["en"], "lines": { "help": { "default": true } } }""");
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);
        var titles = new Dictionary<string, string> { ["en"] = "A film" };
        var good = new StepsDocument(Json.FormatVersion, "good", 1, 0, false, ["en"], titles, []);
        var lost = new StepsDocument(Json.FormatVersion, "lost", 2, 0, false, ["en"], titles, [], Line: "helpp");

        var described = Describe.Build(
            workspace,
            [new DescribedStory(good, null, null), new DescribedStory(lost, null, null)],
            [new StoryPlace("good", 1, null), new StoryPlace("lost", 2, "helpp")],
            story: null,
            language: null);

        var stories = described["stories"]!.AsArray().Select(s => s!.AsObject()).ToDictionary(s => s["slug"]!.GetValue<string>());

        Assert.Empty(stories["good"]["problems"]!.AsArray());
        Assert.Equal("01", stories["good"]["number"]!.GetValue<string>());
        Assert.Contains("helpp", Assert.Single(stories["lost"]["problems"]!.AsArray())!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: describe --json answers in one shape, so a reader never has to ask whether a key is there.
    /// A story whose film cannot be placed carries every key a placed story carries, in the same order:
    /// its descriptions worked out from the story as for any other, and "lastRender" null.
    /// </summary>
    [Fact]
    public void Describe_gives_a_story_with_no_place_the_keys_of_a_placed_one()
    {
        Directory.CreateDirectory(root);
        var config = Config("""{ "languages": ["en", "pl"], "lines": { "docs": {} } }""");
        var said = new Dictionary<string, string> { ["en"] = "What it shows", ["pl"] = "Co pokazuje" };
        DescribedStory Told(string slug, string? line)
            => new(new StepsDocument(Json.FormatVersion, slug, 1, 0, false, ["en", "pl"], said, [], Line: line, Descriptions: said), null, null);

        var listed = Describe.Build(
            new Workspace(root, config, ProjectPaths.For(root, config), null, null),
            [Told("placed", "docs"), Told("astray", "nowhere")],
            [new StoryPlace("placed", 1, "docs"), new StoryPlace("astray", 1, "nowhere")],
            story: null,
            language: null)["stories"]!.AsArray().ToDictionary(s => s!["slug"]!.GetValue<string>(), s => s!.AsObject());

        Assert.Equal(listed["placed"].Select(p => p.Key), listed["astray"].Select(p => p.Key));
        Assert.Equal(listed["placed"]["descriptions"]!.ToJsonString(), listed["astray"]["descriptions"]!.ToJsonString());
        Assert.Null(listed["astray"]["lastRender"]);
        Assert.NotEmpty(listed["astray"]["problems"]!.AsArray());
    }

    // --- pages ------------------------------------------------------------------------------------

    /// <summary>
    /// Why: a card's page is filled in one pass, so a title that reads "{slug}" stays that title rather
    /// than becoming the slug — on a project's own page as on a composed card, and in a card's text.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_title_that_reads_like_a_placeholder_stays_a_title()
    {
        var words = new Dressing.CardWords("Look at {slug}", "a-story", "en", "07", Text: "{number}");

        Assert.Equal("<h1>Look at {slug}</h1><p>a-story 07 {number}</p>", Dressing.Fill("<h1>{title}</h1><p>{slug} {number} {text}</p>", words, null));
        Assert.Equal("Look at {slug} — a-story", Dressing.TextFor("{title} — {slug}", "Look at {slug}", "a-story"));
    }

    /// <summary>
    /// Why: a page with neither a head nor a body gets the brand's style after its doctype and html
    /// tag, never before the doctype, which would put the page in quirks mode.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_brand_never_goes_before_the_doctype()
    {
        var brand = BrandStyle.Default;

        var html = brand.Apply("<!DOCTYPE html><html lang=\"en\"><p>x</p></html>", null);
        Assert.StartsWith("<!DOCTYPE html><html lang=\"en\"><style id=\"cueline-brand\">", html, StringComparison.Ordinal);

        Assert.StartsWith("<!doctype html><style id=\"cueline-brand\">", brand.Apply("<!doctype html>\n<p>x</p>", null), StringComparison.Ordinal);
        Assert.StartsWith("<style id=\"cueline-brand\">", brand.Apply("<p>x</p>", null), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a project without "brand" must get guide.html byte for byte as before; and a brand reads
    /// its logo once, however many pages ask for it, without becoming a different brand for it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_guide_without_a_brand_is_as_it_was_and_the_logo_is_read_once()
    {
        var plan = new FilmPlan([new FilmSegment(1, 0, 4000)], [], [new StepFrame(1, 1000)], 4000);
        var steps = new StepsDocument("1", "a-story", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "A story" },
            [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new("Start", ["Open the calendar."]) })]);

        Assert.Equal(Guide.Html(plan, steps, "en"), Guide.Html(plan, steps, "en", BrandStyle.From(null, ProjectPaths.Defaults(root))));

        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "logo.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
        var brand = BrandStyle.From(new BrandEntry { Logo = "logo.svg" }, ProjectPaths.Defaults(root));
        var fresh = BrandStyle.From(new BrandEntry { Logo = "logo.svg" }, ProjectPaths.Defaults(root));

        var first = brand.LogoUrl();
        File.Delete(Path.Combine(root, "logo.svg"));

        Assert.Equal(first, brand.LogoUrl());
        Assert.Equal(fresh, brand);
    }

    // --- the index --------------------------------------------------------------------------------

    /// <summary>
    /// Why: "index.extra[].files" names files in the folder, not paths. A pattern that cannot be one is
    /// said by doctor (and the render's own checks) before any film is made, and the index made after a
    /// film only warns about it — a film that is there must never be reported as a failed run.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_bad_extra_pattern_is_said_early_and_only_warned_about_after_a_film()
    {
        Directory.CreateDirectory(Path.Combine(root, "docs"));
        const string json = """
            { "paths": { "films": "films" }, "index": { "extra": [ { "folder": "docs", "files": "../*.pdf" } ] },
              "lines": { "admin": { "index": { "extra": [ { "folder": "docs", "files": ["ok.pdf", "a/b.pdf"] } ] } } } }
            """;
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);

        var problems = ConfigLayers.Problems(JsonNode.Parse(json)!.AsObject());

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("\"index.extra\"", StringComparison.Ordinal) && p.Contains("../*.pdf", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("\"lines.admin.index.extra\"", StringComparison.Ordinal) && p.Contains("a/b.pdf", StringComparison.Ordinal));

        FilmIndex.AfterFilms(root, TextWriter.Null);
        Assert.True(File.Exists(Path.Combine(root, "films", "index.html")));
    }

    /// <summary>
    /// Why: films may be put anywhere, even in the project's root; looking for their manifests must not
    /// walk node_modules, .git, bin, obj or hidden folders.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Manifests_are_not_looked_for_in_packages_builds_or_hidden_folders()
    {
        foreach (var folder in new[] { "films/a/en", "node_modules/x", ".git/y", "bin/Debug", "obj/z", ".cache/w", "src/obj" })
        {
            Directory.CreateDirectory(Path.Combine(root, folder));
            File.WriteAllText(Path.Combine(root, folder, "a-en" + FilmManifest.Suffix), "{}");
        }

        var found = FilmIndex.ManifestsIn(root).Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).ToList();

        Assert.Equal(["films/a/en/a-en" + FilmManifest.Suffix], found);
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// A project whose tests list <paramref name="stories"/> and note every listing run in listings.txt.
    /// </summary>
    private Workspace Listing(string stories)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "stories.src"), stories);

        var command = OperatingSystem.IsWindows()
            ? "copy /y stories.src \"%CUELINE_WORK%\\stories.json\" >nul & echo listed>> listings.txt"
            : "cp stories.src \"$CUELINE_WORK/stories.json\"; echo listed >> listings.txt";
        var config = Config(new JsonObject { ["test"] = new JsonObject { ["command"] = command } }.ToJsonString());

        return new Workspace(root, config, ProjectPaths.For(root, config), null, null);
    }

    private ProjectConfig Config(string json)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);

        return ProjectConfig.Load(root);
    }

    [CuelineStory(Slug = "intro.v2")]
    private sealed class Dotted
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "One.")];
    }
}

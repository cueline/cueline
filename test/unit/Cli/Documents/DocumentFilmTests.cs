using Cueline.Artifacts;
using Cueline.Cli.Documents;
using Cueline.Cli.Mcp;


namespace Cueline.Tests;

/// <summary>
/// A film made from a Markdown document: the document's sections become boards, its paragraphs the
/// narration, and the story that plays them is written by Cueline.
/// </summary>
public sealed class DocumentFilmTests : IDisposable
{
    private const string Strategy = """
        # Nasza strategia **marketingowa**

        Krótko o tym, jak sprzedajemy w przyszłym roku.

        ## Do kogo mówimy
        - Małe firmy usługowe
        - Osoby, które dopiero zaczynają

        Mówimy do ludzi, którzy nie mają czasu na [długie](https://example.com) instrukcje.

        ## Gdzie nas widać
        <!-- scene: kanaly.html -->
        1. LinkedIn
        2. YouTube

        Widać nas tam, gdzie te osoby już są.
        """;

    private readonly string folder = Path.Combine(Path.GetTempPath(), "cueline-document-" + Guid.NewGuid().ToString("N"));

    public DocumentFilmTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    /// <summary>
    /// Why: the person writes an ordinary document; its title, sections, points and paragraphs are what
    /// the film shows and says, without the Markdown's marks, and a section may name a scene of its own.
    /// </summary>
    [Fact]
    public void Reads_the_title_the_boards_their_points_and_what_is_said()
    {
        var film = DocumentFilm.Parse(Strategy, "strategia.md");

        Assert.Equal("Nasza strategia marketingowa", film.Title);
        Assert.Equal(3, film.Sections.Count);
        Assert.Null(film.Sections[0].Heading);
        Assert.Equal("Krótko o tym, jak sprzedajemy w przyszłym roku.", film.Sections[0].Narration);
        Assert.Equal(["Małe firmy usługowe", "Osoby, które dopiero zaczynają"], film.Sections[1].Points);
        Assert.Equal("Mówimy do ludzi, którzy nie mają czasu na długie instrukcje.", film.Sections[1].Narration);
        Assert.Equal("kanaly.html", film.Sections[2].Scene);
        Assert.Equal(["LinkedIn", "YouTube"], film.Sections[2].Points);
        Assert.Throws<CuelineException>(() => DocumentFilm.Parse("## Only a section", "x.md"));
    }

    /// <summary>
    /// Why: the boards are filmed frame by frame, so they move only by opacity and transform, on times
    /// that fall on whole frames, and take the brand's colours.
    /// </summary>
    [Fact]
    public void Draws_a_board_that_records_smoothly_in_the_brand_colours()
    {
        var section = new DocumentSection("Do kogo mówimy", ["Małe firmy", "Początkujący"], "…", null);
        var brand = new BrandEntry { Colors = new BrandColorsEntry { Accent = "#ff6600" } };

        var html = BoardPage.Html("Strategia", section, brand, "pl");

        Assert.Contains("#ff6600", html, StringComparison.Ordinal);
        Assert.Contains("animation-delay:600ms", html, StringComparison.Ordinal);
        Assert.Contains("animation-delay:1400ms", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.Ordinal);
        Assert.DoesNotContain("http", html, StringComparison.Ordinal);
        Assert.Equal(2.8, BoardPage.Seconds(2), 3);
    }

    /// <summary>
    /// Why: film_from_document writes a story the person never has to open: one clip per section, the
    /// narration in each language that has a document, boards per language — and never overwrites a
    /// story the person wrote.
    /// </summary>
    [Fact]
    public async Task Makes_the_boards_and_the_story_in_every_language_with_a_document()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder, films: Path.Combine(folder, BeginnerTools.DefaultFolder)));
        await mcp.CallAsync("create_project", new() { ["languages"] = "pl, en, de" });
        File.WriteAllText(Path.Combine(folder, "strategia.md"), Strategy);
        File.WriteAllText(Path.Combine(folder, "strategia.en.md"), """
            # Our marketing strategy

            How we sell next year.

            ## Who we talk to
            - Small service firms
            - People just starting

            We talk to people with no time for long manuals.

            ## Where we are seen
            - LinkedIn
            - YouTube

            We are where these people already are.
            """);

        var made = await mcp.CallAsync("film_from_document", new() { ["document"] = "strategia.md" });
        var json = McpHarness.Json(made);
        var root = Path.Combine(folder, BeginnerTools.DefaultFolder);
        var story = File.ReadAllText(json.GetProperty("story").GetString()!);

        Assert.False(made.IsError ?? false, McpHarness.Text(made));
        Assert.Equal("nasza-strategia-marketingowa", json.GetProperty("slug").GetString());
        Assert.Equal("de", json.GetProperty("without")[0].GetString());
        Assert.StartsWith(DocumentStory.Marker, story, StringComparison.Ordinal);
        Assert.Contains("[CuelineStory(Slug = \"nasza-strategia-marketingowa\", Title = \"Nasza strategia marketingowa\")]", story, StringComparison.Ordinal);
        Assert.Contains("[CuelineTitle(\"en\", \"Our marketing strategy\")]", story, StringComparison.Ordinal);
        Assert.Contains("Step.Clip(\"{assets}/nasza-strategia-marketingowa/02-{lang}.html\", length: TimeSpan.FromSeconds(2.8))", story, StringComparison.Ordinal);
        Assert.Contains(".Cue(\"en\", \"We talk to people with no time for long manuals.\")", story, StringComparison.Ordinal);
        Assert.Contains("Step.Clip(\"kanaly.html\")", story, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(root, ".cueline", "assets", "nasza-strategia-marketingowa", "02-en.html")));
        Assert.False(File.Exists(Path.Combine(root, ".cueline", "assets", "nasza-strategia-marketingowa", "03-pl.html")));

        // Made again: the story is replaced. A story of the person's own under the same name is not.
        Assert.False((await mcp.CallAsync("film_from_document", new() { ["document"] = "strategia.md" })).IsError ?? false);
        File.WriteAllText(Path.Combine(root, "Stories", "Mine.cs"), "// mine");
        var refused = await mcp.CallAsync("film_from_document", new() { ["document"] = "strategia.md", ["slug"] = "mine" });
        Assert.True(refused.IsError);
        Assert.Equal("// mine", File.ReadAllText(Path.Combine(root, "Stories", "Mine.cs")));
    }

    /// <summary>
    /// Why: a film made from a document is a new film, so the agent asks the person what it is about and
    /// hands it over; it is written into the story in the document's language, on one line, and the other
    /// languages are described by their own narration. Without one, the story declares none.
    /// </summary>
    [Fact]
    public async Task Writes_the_description_the_person_gave_into_the_story()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder, films: Path.Combine(folder, BeginnerTools.DefaultFolder)));
        await mcp.CallAsync("create_project", new() { ["languages"] = "pl, en" });
        File.WriteAllText(Path.Combine(folder, "strategia.md"), Strategy);

        var described = await mcp.CallAsync(
            "film_from_document",
            new() { ["document"] = "strategia.md", ["description"] = "  Jak sprzedajemy\n w przyszłym \"roku\".  " });
        var story = File.ReadAllText(McpHarness.Json(described).GetProperty("story").GetString()!);

        Assert.False(described.IsError ?? false, McpHarness.Text(described));
        Assert.Contains("[CuelineDescription(\"pl\", \"Jak sprzedajemy w przyszłym \\\"roku\\\".\")]\n", story, StringComparison.Ordinal);
        Assert.DoesNotContain("[CuelineDescription(\"en\"", story, StringComparison.Ordinal);

        var plain = await mcp.CallAsync("film_from_document", new() { ["document"] = "strategia.md" });

        Assert.DoesNotContain("CuelineDescription", File.ReadAllText(McpHarness.Json(plain).GetProperty("story").GetString()!), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: every way an agent is told to make a new film — the house rules in C# and TypeScript, the
    /// beginner's instructions and the write_story prompt — has it ask the person for a one-sentence
    /// description and write it into the story, so no new film is published without saying what it is.
    /// </summary>
    [Fact]
    public void Every_instruction_for_a_new_film_asks_for_its_description()
    {
        Assert.Contains("[CuelineStory(Description = ", HouseRules.Rules, StringComparison.Ordinal);
        Assert.Contains("[CuelineDescription(lang, ", HouseRules.Rules, StringComparison.Ordinal);
        Assert.Contains("description: { en: ", HouseRules.TypeScriptRules, StringComparison.Ordinal);
        Assert.Contains("what it is about, in one sentence", HouseRules.Beginner, StringComparison.Ordinal);
        Assert.Contains("sentence as description", HouseRules.Beginner, StringComparison.Ordinal);
        Assert.Contains("write it as the story's description", HouseRules.WriteStory("exporting", ["en"]), StringComparison.Ordinal);
        Assert.Contains("write it as the story's description", HouseRules.WriteStory("exporting", ["en"], typeScript: true), StringComparison.Ordinal);
    }

    /// <summary>Why: a document outside the person's folder is not read through the server.</summary>
    [Fact]
    public async Task Refuses_a_document_outside_the_folder()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.BeginnerOptions(folder, films: Path.Combine(folder, BeginnerTools.DefaultFolder)));
        await mcp.CallAsync("create_project", []);

        var outside = await mcp.CallAsync("film_from_document", new() { ["document"] = "../elsewhere.md" });

        Assert.True(outside.IsError);
        Assert.Contains("outside", McpHarness.Text(outside), StringComparison.Ordinal);
    }

    /// <summary>Why: a title in any language becomes a slug and a class name a film and C# accept.</summary>
    [Fact]
    public void Makes_a_slug_and_a_class_name_from_a_title()
    {
        Assert.Equal("zolta-lodz-2027", DocumentStory.SlugOf("Żółta łódź – 2027!"));
        Assert.Equal("ZoltaLodz2027", DocumentStory.ClassOf("zolta-lodz-2027"));
        Assert.Equal("Film2027Plan", DocumentStory.ClassOf("2027-plan"));
    }
}

using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// Films named by "paths.film": numbered by their place in their line, several to a folder, cleared
/// one film at a time and found again under any number.
/// </summary>
public sealed class FilmLayoutTests : IDisposable
{
    private readonly TempFolder root = new();

    /// <summary>
    /// Why: {number} is where a story stands in its line, not its Order. Orders are spaced out (10, 20
    /// … 130) so stories can be put between them, and the films must still read 01, 02 … 15 — the
    /// fifteenth story with Order 130 is "15". Ties stand by slug; a story with no Order has no number.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Numbers_a_story_by_its_place_in_its_line_not_by_its_order()
    {
        // Fourteen stories spaced five apart, then one with Order 130, and one with none.
        var spaced = Enumerable.Range(1, 14).Select(i => ($"story-{i:00}", i * 5)).Append(("story-15", 130)).Append(("loose", 0));

        var numbers = StoryNumbering.ByPosition(spaced);

        Assert.Equal("01", numbers["story-01"]);
        Assert.Equal("14", numbers["story-14"]);
        Assert.Equal("15", numbers["story-15"]);
        Assert.Equal("", numbers["loose"]);

        var tied = StoryNumbering.ByPosition([("b", 5), ("a", 5), ("c", 1)]);

        Assert.Equal("01", tied["c"]);
        Assert.Equal("02", tied["a"]);
        Assert.Equal("03", tied["b"]);
    }

    /// <summary>
    /// Why: numbers are two digits so films sort as they are watched, and three once a line has a
    /// hundred numbered stories — the width follows how many there are, not how large an Order is.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Widens_the_number_only_for_a_line_of_a_hundred_stories()
    {
        Assert.Equal("02", StoryNumbering.ByPosition([("a", 500), ("b", 900)])["b"]);

        var hundred = StoryNumbering.ByPosition(Enumerable.Range(1, 100).Select(i => ($"s{i}", i)));

        Assert.Equal("001", hundred["s1"]);
        Assert.Equal("100", hundred["s100"]);
    }

    /// <summary>
    /// Why: each line of films is numbered on its own — the admin course starts at 01 whatever the
    /// user course holds — and a story that names no line is counted in the line marked default.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Counts_each_line_on_its_own()
    {
        var lines = new Dictionary<string, JsonObject>
        {
            ["admin"] = new(),
            ["user"] = new() { ["default"] = true },
        };
        StoryEntry[] stories =
        [
            new("settings", 30, Line: "admin"),
            new("users", 10, Line: "admin"),
            new("booking", 20),
            new("sign-in", 10, Line: "user"),
            new("about", null),
        ];

        var numbers = StoryNumbering.InLines(stories, lines);

        Assert.Equal("01", numbers["users"]);
        Assert.Equal("02", numbers["settings"]);
        Assert.Equal("01", numbers["sign-in"]);
        Assert.Equal("02", numbers["booking"]);
        Assert.Equal("", numbers["about"]);
        Assert.Equal("", StoryNumbering.Of("not-a-story", stories, lines));
        Assert.Equal("02", StoryNumbering.Of("settings", stories, lines));
    }

    /// <summary>
    /// Why: a flat layout puts a whole line in one folder — artifacts/filmy/15-ustawienia-firmy-pl.mp4 —
    /// and films sharing a folder name their guide and pictures after themselves, while a film with a
    /// folder of its own keeps guide.md and frames/ as before.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_flat_layout_names_the_film_and_its_guide_after_the_film()
    {
        Directory.CreateDirectory(root);
        var paths = ProjectPaths.Defaults(root);

        var flat = FilmFiles.For(paths, "filmy/{number}-{slug}-{lang}", StorySlug.Parse("ustawienia-firmy"), Language.Parse("pl"), "15");

        Assert.Equal(Path.Combine(paths.Films, "filmy"), flat.Folder);
        Assert.Equal("15-ustawienia-firmy-pl", flat.Name);
        Assert.Equal(Path.Combine(paths.Films, "filmy", "15-ustawienia-firmy-pl.mp4"), flat.Film);
        Assert.False(FilmFiles.OwnsFolder("filmy/{number}-{slug}-{lang}"));
        Assert.Equal(
            new GuideFiles("15-ustawienia-firmy-pl.guide.md", "15-ustawienia-firmy-pl.guide.html", "15-ustawienia-firmy-pl.frames", "15-ustawienia-firmy-pl.guide"),
            FilmFiles.GuideFor("filmy/{number}-{slug}-{lang}", flat));
        Assert.Equal("15-ustawienia-firmy-pl.guide.mkdocs.md", FilmFiles.GuideFor("filmy/{number}-{slug}-{lang}", flat).Export("mkdocs"));

        var own = FilmFiles.For(paths, null, StorySlug.Parse("ustawienia-firmy"), Language.Parse("pl"), "15");

        Assert.True(FilmFiles.OwnsFolder(null));
        Assert.True(FilmFiles.OwnsFolder("{lang}/{slug}/{number}-{slug}"));
        Assert.Equal(GuideFiles.Default, FilmFiles.GuideFor(null, own));
        Assert.Equal(new GuideFiles("guide.md", "guide.html", "frames", "guide"), GuideFiles.Default);
        Assert.Equal("guide.mkdocs.md", GuideFiles.Default.Export("mkdocs"));
    }

    /// <summary>
    /// Why: in a shared folder, cutting a film again must take away only that film's files — film,
    /// subtitles, poster, versions for feeds, guide, pictures — including the ones left under an old
    /// number when the story moved in its line, and never a neighbour's or the folder itself.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Clearing_a_shared_folder_takes_only_that_films_files_under_any_number()
    {
        Directory.CreateDirectory(root);
        var paths = ProjectPaths.Defaults(root);
        var folder = Path.Combine(paths.Films, "filmy");
        string[] own =
        [
            "15-a-pl.mp4", "15-a-pl.vtt", "15-a-pl.srt", "15-a-pl.chapters.txt", "15-a-pl.poster.png",
            "15-a-pl.vertical.mp4", "15-a-pl.guide.md", "15-a-pl.guide.html", "15-a-pl.guide.mkdocs.md",
            "03-a-pl.mp4", "03-a-pl.vtt", "a-pl.mp4",
        ];
        string[] neighbours = ["15-b-pl.mp4", "14-b-pl.mp4", "15-a-en.mp4", "15-ab-pl.mp4", "15-b-a-pl.mp4", "notes.txt"];

        Directory.CreateDirectory(Path.Combine(folder, "15-a-pl.frames"));
        Directory.CreateDirectory(Path.Combine(folder, "15-b-pl.frames"));
        File.WriteAllText(Path.Combine(folder, "15-a-pl.frames", "step-01.png"), "old");
        File.WriteAllText(Path.Combine(folder, "15-b-pl.frames", "step-01.png"), "neighbour");

        foreach (var file in own.Concat(neighbours))
            File.WriteAllText(Path.Combine(folder, file), file);

        var film = FilmFiles.Clear(paths, "filmy/{number}-{slug}-{lang}", StorySlug.Parse("a"), Language.Parse("pl"), "16");

        Assert.Equal(new FilmFile(folder, "16-a-pl"), film);
        Assert.True(Directory.Exists(folder));
        Assert.All(own, f => Assert.False(File.Exists(Path.Combine(folder, f)), f));
        Assert.False(Directory.Exists(Path.Combine(folder, "15-a-pl.frames")));
        Assert.All(neighbours, f => Assert.True(File.Exists(Path.Combine(folder, f)), f));
        Assert.True(File.Exists(Path.Combine(folder, "15-b-pl.frames", "step-01.png")));
    }

    /// <summary>
    /// Why: a film with a folder of its own loses the folder before it is cut again, as it always has —
    /// and when the number is in the folder's name, the folder under the old number goes too, along
    /// with a parent left empty, while the story's other languages and other stories stay.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Clearing_a_folder_of_its_own_takes_the_old_numbers_folder_too()
    {
        Directory.CreateDirectory(root);
        var paths = ProjectPaths.Defaults(root);
        const string pattern = "{number}-{slug}/{lang}/{slug}-{lang}";

        foreach (var (folder, file) in new[]
                 {
                     ("03-a/pl", "a-pl.mp4"), ("03-a/en", "a-en.mp4"), ("05-a/pl", "a-pl.mp4"),
                     ("07-x/pl", "x-pl.mp4"), ("a/pl", "a-pl.mp4"), ("04-b/pl", "b-pl.mp4"),
                 })
        {
            Directory.CreateDirectory(Path.Combine(paths.Films, folder, "frames"));
            File.WriteAllText(Path.Combine(paths.Films, folder, file), "film");
        }

        var film = FilmFiles.Clear(paths, pattern, StorySlug.Parse("a"), Language.Parse("pl"), "05");

        Assert.Equal(new FilmFile(Path.Combine(paths.Films, "05-a", "pl"), "a-pl"), film);
        Assert.False(Directory.Exists(Path.Combine(paths.Films, "03-a", "pl")));
        Assert.False(Directory.Exists(Path.Combine(paths.Films, "05-a", "pl")));
        Assert.False(Directory.Exists(Path.Combine(paths.Films, "a")));
        Assert.True(File.Exists(Path.Combine(paths.Films, "03-a", "en", "a-en.mp4")));
        Assert.True(File.Exists(Path.Combine(paths.Films, "04-b", "pl", "b-pl.mp4")));
        Assert.True(File.Exists(Path.Combine(paths.Films, "07-x", "pl", "x-pl.mp4")));

        // The default layout: the film's own folder goes, exactly as ProjectRoot.ClearFilmFolder did.
        var old = ProjectRoot.FilmFolderFor("a", "pl", root);
        Directory.CreateDirectory(Path.Combine(old, "frames"));

        Assert.Equal(new FilmFile(old, "a-pl"), FilmFiles.Clear(paths, null, StorySlug.Parse("a"), Language.Parse("pl"), "05"));
        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(paths.Films));
    }

    /// <summary>
    /// Why: commands that read a finished film (scan, whats-new, the MCP server) must find it wherever
    /// "paths.film" put it and under whatever number it was cut with, without counting the line — here
    /// artifacts/filmy/15-ustawienia-firmy-pl.mp4.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_a_finished_film_under_any_number()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, ProjectConfig.FileName),
            """{ "languages": ["pl", "en"], "paths": { "films": "artifacts/filmy", "film": "{number}-{slug}-{lang}" } }""");

        var project = ProjectConfig.Load(root);
        var paths = ProjectPaths.For(root, project);

        Directory.CreateDirectory(paths.Films);
        File.WriteAllText(Path.Combine(paths.Films, "15-ustawienia-firmy-pl.mp4"), "film");
        File.WriteAllText(Path.Combine(paths.Films, "15-ustawienia-firmy-pl.vertical.mp4"), "version");
        File.WriteAllText(Path.Combine(paths.Films, "16-ustawienia-firmy-2-pl.mp4"), "neighbour");

        var found = Assert.Single(FilmFiles.Existing(paths, project.Paths.Film, StorySlug.Parse("ustawienia-firmy"), Language.Parse("pl")));

        Assert.Equal(Path.Combine(root, "artifacts", "filmy", "15-ustawienia-firmy-pl.mp4"), found.Film);
        Assert.Empty(FilmFiles.Existing(paths, project.Paths.Film, StorySlug.Parse("ustawienia-firmy"), Language.Parse("en")));
        var scanned = Assert.Single(Scan.Films("ustawienia-firmy", null, root, project));

        Assert.Equal(found.Film, scanned.Film);
        Assert.Equal("pl", scanned.Language);
    }

    /// <summary>
    /// Why: backward compatibility and cost. A film named without {number} — every project that left
    /// "paths.film" out — must be cut without counting the line: no listing run of the tests, no
    /// reading of every story.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Counts_the_line_only_when_the_name_has_a_number()
    {
        Directory.CreateDirectory(root);
        var config = new ProjectConfig();

        // No assembly and no "test.command": counting the stories here could only fail.
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);

        Assert.Null(await workspace.NumberForAsync("a", config));
        Assert.Null(await workspace.NumberForAsync("a", new ProjectConfig { Paths = new PathsEntry { Film = "{lang}/{slug}" } }));
        await Assert.ThrowsAsync<Cueline.Render.RenderException>(
            () => workspace.NumberForAsync("a", new ProjectConfig { Paths = new PathsEntry { Film = "{lang}/{number}-{slug}" } }));
    }

    /// <summary>
    /// Why: a story's line can name its films differently from the rest of the project. The MCP server
    /// and scan find the story's guide and film by the line the story was recorded in — read from its
    /// steps.json — so a guide named after its film in a shared folder is found too.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_a_storys_guide_by_the_line_it_was_recorded_in()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, ProjectConfig.FileName),
            """{ "languages": ["en"], "lines": { "admin": { "paths": { "film": "admin/{number}-{slug}-{lang}" } } } }""");

        var project = ProjectConfig.Load(root);
        var paths = ProjectPaths.For(root, project);
        var steps = new StepsDocument(
            Json.FormatVersion, "settings", 30, 0, false, ["en"], new Dictionary<string, string>(), [], Line: "admin");

        Json.Write(steps, paths.WorkFor("settings"), StepsFile.FileName);

        var folder = Path.Combine(paths.Films, "admin");

        Directory.CreateDirectory(Path.Combine(folder, "02-settings-en.frames"));
        File.WriteAllText(Path.Combine(folder, "02-settings-en.mp4"), "film");
        File.WriteAllText(Path.Combine(folder, "02-settings-en.guide.md"), "# Settings");
        File.WriteAllText(Path.Combine(folder, "01-users-en.guide.md"), "# Users");

        var found = StoryFilms.Guide(root, project, StorySlug.Parse("settings"), Language.Parse("en"));

        Assert.NotNull(found);
        Assert.Equal(new FilmFile(folder, "02-settings-en"), found.Value.Film);
        Assert.Equal("02-settings-en.guide.md", found.Value.Files.Page);
        Assert.Equal("02-settings-en.frames", found.Value.Files.Frames);
        Assert.Equal(Path.Combine(folder, "02-settings-en.mp4"), StoryFilms.Film(root, project, StorySlug.Parse("settings"), Language.Parse("en"))?.Film);
        Assert.Null(StoryFilms.Guide(root, project, StorySlug.Parse("users"), Language.Parse("en")));
    }

    /// <summary>
    /// Why: found by rendering a real project end to end. A story that moved in its line left its
    /// variant under the old number (<c>02-a-en-short.mp4</c>), where nothing would ever replace it and
    /// the index listed it beside the new film, with the old number on its cards. Under an old number
    /// the film goes whole, its declared variants with it; cutting the film again under its current
    /// number keeps its variants (the rule: re-cutting a film never deletes its variants) — and
    /// a file that only looks like one (a variant nobody declared) and the neighbours stay.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Clearing_a_shared_folder_takes_the_films_variants_under_an_old_number()
    {
        Directory.CreateDirectory(root);
        var paths = ProjectPaths.Defaults(root);
        var folder = Path.Combine(paths.Films, "line");
        const string pattern = "line/{number}-{slug}-{lang}";

        string[] own = ["02-a-en.mp4", "02-a-en-short.mp4", "02-a-en-short.vtt", "02-a-en-short.film.json", "01-a-en.mp4"];
        string[] kept = ["01-a-en-short.mp4", "02-a-en-backup.mp4", "02-a-pl-short.mp4", "03-b-en-short.mp4", "01-ab-en-short.mp4", "notes.txt"];

        Directory.CreateDirectory(folder);

        foreach (var file in own.Concat(kept))
            File.WriteAllText(Path.Combine(folder, file), file);

        var film = FilmFiles.Clear(paths, pattern, StorySlug.Parse("a"), Language.Parse("en"), "01", ["short", "social"]);

        Assert.Equal(new FilmFile(folder, "01-a-en"), film);
        Assert.All(own, f => Assert.False(File.Exists(Path.Combine(folder, f)), f));
        Assert.All(kept, f => Assert.True(File.Exists(Path.Combine(folder, f)), f));

        // Without variants named, a file after the film's name with a suffix is not the film's.
        File.WriteAllText(Path.Combine(folder, "01-a-en-short.mp4"), "variant");
        FilmFiles.Clear(paths, pattern, StorySlug.Parse("a"), Language.Parse("en"), "01");
        Assert.True(File.Exists(Path.Combine(folder, "01-a-en-short.mp4")));
    }

    public void Dispose() => root.Dispose();
}

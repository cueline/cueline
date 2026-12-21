using System.Globalization;
using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// <c>cueline index</c>: the one page of every film, made from the manifests the cut writes beside the
/// films — never from the stories' code.
/// </summary>
public sealed class FilmIndexTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    [CuelineStory(Slug = "invoice", Order = 1)]
    private sealed class Invoice
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Start").Chapter("pl", "Początek").Cue("en", "Open the invoices.", "Then pick one.").Cue("pl", "Otwórz faktury."),
            Step.Still(),
            Step.Still().Chapter("en", "Paying").Cue("en", "Press pay."),
        ];
    }

    public FilmIndexTests() => Directory.CreateDirectory(root);

    /// <summary>
    /// Why: the index is made from what the cut leaves beside the film, so the cut has to write every
    /// step's start in the finished film — the opening video and title card already counted by the plan
    /// — with its chapter and narration, and a silent step has to start where its picture is taken.
    /// Without this a search result could not open the film at its step.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_cut_writes_a_manifest_with_every_steps_start_beside_the_film()
    {
        var folder = Path.Combine(root, "films", "invoice", "en");
        Directory.CreateDirectory(Path.Combine(folder, "frames"));
        File.WriteAllText(Path.Combine(folder, "invoice-en.mp4"), "film");
        File.WriteAllText(Path.Combine(folder, "invoice-en.vtt"), "WEBVTT");
        File.WriteAllText(Path.Combine(folder, "invoice-en.vertical.mp4"), "film");
        File.WriteAllText(Path.Combine(folder, "guide.html"), "<html>");
        File.WriteAllText(Path.Combine(folder, "frames", "step-01.png"), "png");

        // 3 s of opening before the first step: the plan hands out moments in the finished film.
        var plan = new FilmPlan(
            [new FilmSegment(1, 0, 9000)],
            [new PlacedClip(1, "a.wav", 3000, 1000, "Open the invoices."), new PlacedClip(1, "b.wav", 4200, 900, "Then pick one."),
             new PlacedClip(3, "c.wav", 8000, 900, "Press pay.")],
            [new StepFrame(1, 3500), new StepFrame(2, 6100), new StepFrame(3, 8600)],
            12000);

        var written = FilmManifests.Write(
            plan, Steps(), "en", line: null, number: "01", variant: null, folder, "invoice-en",
            GuideFiles.Default, [SocialFormat.Vertical, SocialFormat.Square]);

        Assert.Equal(Path.Combine(folder, "invoice-en.film.json"), written);

        var manifest = FilmManifest.TryRead(written)!;

        Assert.Equal(("invoice", "en", "01", 12000), (manifest.Slug, manifest.Language, manifest.Number, manifest.DurationMs));
        Assert.Equal("invoice-en.mp4", manifest.Film);
        Assert.Equal(["invoice-en.vtt"], manifest.Subtitles!);
        Assert.Equal(["vertical"], manifest.Formats!.Select(f => f.Name));
        Assert.Equal("guide.html", manifest.Guide);
        Assert.Equal([3000, 6100, 8000], manifest.Steps.Select(s => s.StartMs!.Value));
        Assert.Equal("Start", manifest.Steps[0].Chapter);
        Assert.Equal(["Open the invoices.", "Then pick one."], manifest.Steps[0].Narration!);
        Assert.Equal("frames/step-01.png", manifest.Steps[0].Frame);
        Assert.Null(manifest.Steps[1].Frame);
    }

    /// <summary>
    /// Why: the manifest is named after its film so that whatever clears the film clears it too — in a
    /// folder of the film's own, in a folder shared by a whole line, and for a variant — or the index
    /// would go on listing a film that is gone.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_manifest_goes_with_its_film()
    {
        var paths = ProjectPaths.For(root, new ProjectConfig { Paths = new PathsEntry { Films = "films" } });

        var own = FilmFiles.For(paths, null, StorySlug.Parse("invoice"), Language.Parse("en"), null);
        Directory.CreateDirectory(own.Folder);
        File.WriteAllText(own.Film, "film");
        File.WriteAllText(own.Beside(FilmManifest.Suffix), "{}");

        FilmFiles.Clear(paths, null, StorySlug.Parse("invoice"), Language.Parse("en"), null);
        Assert.False(File.Exists(own.Beside(FilmManifest.Suffix)));

        const string flat = "{number}-{slug}-{lang}";
        var shared = FilmFiles.For(paths, flat, StorySlug.Parse("invoice"), Language.Parse("en"), "01");
        var neighbour = FilmFiles.For(paths, flat, StorySlug.Parse("orders"), Language.Parse("en"), "02");
        Directory.CreateDirectory(shared.Folder);

        foreach (var film in new[] { shared, neighbour })
        {
            File.WriteAllText(film.Film, "film");
            File.WriteAllText(film.Beside(FilmManifest.Suffix), "{}");
        }

        File.WriteAllText(Path.Combine(shared.Folder, FilmManifest.FileFor("01-invoice-en-short")), "{}");

        FilmFiles.Clear(paths, flat, StorySlug.Parse("invoice"), Language.Parse("en"), "01");
        Assert.False(File.Exists(shared.Beside(FilmManifest.Suffix)));
        Assert.True(File.Exists(neighbour.Beside(FilmManifest.Suffix)));

        Cut.ClearVariant(shared.Folder, "01-invoice-en-short");
        Assert.False(File.Exists(Path.Combine(shared.Folder, FilmManifest.FileFor("01-invoice-en-short"))));
    }

    /// <summary>
    /// Why: the page has a tab for every line, in the order cueline.json lists them, and one tab when
    /// there are no lines; it is one HTML file with its data written into it and styled through the
    /// --cueline-* variables, with the body class a brand aims at.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_page_has_a_tab_per_line()
    {
        Write("""
            {
              "paths": { "films": "films" },
              "index": { "title": { "en": "Help films", "pl": "Filmy pomocy" } },
              "lines": { "customers": { "index": { "title": { "en": "For customers" } } }, "internals": {} }
            }
            """);
        Film("invoice", "en", line: "internals", number: "01");
        Film("welcome", "en", line: "customers", number: "01");

        var page = FilmIndex.Write(root);
        var tabs = page.Data["tabs"]!.AsArray();

        Assert.Equal(Path.Combine(root, "films", "index.html"), page.Path);
        Assert.Equal(["customers", "internals"], tabs.Select(t => t!["name"]!.GetValue<string>()));
        Assert.Equal("For customers", tabs[0]!["title"]!["en"]!.GetValue<string>());
        Assert.Equal("welcome", tabs[0]!["films"]![0]!["slug"]!.GetValue<string>());
        Assert.Equal("invoice", tabs[1]!["films"]![0]!["slug"]!.GetValue<string>());
        Assert.Equal("invoice/en/invoice-en.mp4", tabs[1]!["films"]![0]!["languages"]!["en"]!["film"]!.GetValue<string>());

        var html = File.ReadAllText(page.Path);
        Assert.StartsWith("<!DOCTYPE html>", html, StringComparison.Ordinal);
        Assert.Contains("<body class=\"cueline-index\">", html, StringComparison.Ordinal);
        Assert.Contains("var(--cueline-accent,", html, StringComparison.Ordinal);
        Assert.Contains($"id=\"{FilmIndex.DataElementId}\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("fetch(", html, StringComparison.Ordinal);

        Write("""{ "paths": { "films": "films" } }""");

        Assert.Single(FilmIndex.Build(root).Data["tabs"]!.AsArray());
    }

    /// <summary>
    /// Why: every "show" key is on unless switched off — frames too — and a key switched off takes its
    /// part out of the page: posters, subtitles, frames with the guide, variants, versions for feeds.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Show_switches_take_their_part_out_of_the_page()
    {
        Assert.True(new IndexShowEntry().Frames);

        Write("""{ "paths": { "films": "films" } }""");
        Film("invoice", "en", line: null, number: null, variant: "short");

        var all = Version(FilmIndex.Build(root));
        Assert.NotNull(all["poster"]);
        Assert.NotNull(all["guide"]);
        Assert.NotNull(all["steps"]![0]!["frame"]);
        Assert.Equal(["VTT"], all["subtitles"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()));
        Assert.Equal(["short"], all["variants"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()));
        Assert.Equal(["vertical"], all["formats"]!.AsArray().Select(s => s!["name"]!.GetValue<string>()));

        Write("""
            { "paths": { "films": "films" },
              "index": { "show": { "films": false, "posters": false, "subtitles": false, "frames": false, "variants": false, "formats": false } } }
            """);

        var page = FilmIndex.Build(root);
        var none = Version(page);
        Assert.Null(none["poster"]);
        Assert.Null(none["guide"]);
        Assert.Null(none["steps"]![0]!["frame"]);
        Assert.Empty(none["subtitles"]!.AsArray());
        Assert.Empty(none["variants"]!.AsArray());
        Assert.Empty(none["formats"]!.AsArray());
        Assert.False(page.Data["tabs"]![0]!["show"]!["films"]!.GetValue<bool>());
    }

    /// <summary>
    /// Why: a line changes what its own tab shows — "show" and "extra" — and nothing else of the page;
    /// where the page goes and its search stay one for the whole project, and a line that tries to change
    /// them is refused, naming "index".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_line_changes_what_its_own_tab_shows()
    {
        Write("""
            { "paths": { "films": "films" },
              "lines": { "customers": {}, "internals": { "index": { "show": { "frames": false } } } } }
            """);
        Film("welcome", "en", line: "customers", number: null);
        Film("invoice", "en", line: "internals", number: null);

        var tabs = FilmIndex.Build(root).Data["tabs"]!.AsArray();

        Assert.True(tabs[0]!["show"]!["frames"]!.GetValue<bool>());
        Assert.NotNull(tabs[0]!["films"]![0]!["languages"]!["en"]!["steps"]![0]!["frame"]);
        Assert.False(tabs[1]!["show"]!["frames"]!.GetValue<bool>());
        Assert.Null(tabs[1]!["films"]![0]!["languages"]!["en"]!["steps"]![0]!["frame"]);

        Write("""{ "lines": { "internals": { "index": { "path": "elsewhere.html" } } } }""");

        var refused = Assert.Throws<ProjectConfigException>(() => ProjectConfig.LoadFor(root, new ConfigScope("internals")));
        Assert.Contains("\"index\" in line \"internals\"", refused.Message, StringComparison.Ordinal);
        Assert.Contains("\"index.path\"", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: files from outside Cueline are on the page only where "index.extra" names them — a folder
    /// and which files of it, one pattern as a string — each folder a group of its own, linked relative
    /// to the page; a line's own "extra" replaces the project's in its tab.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Extra_folders_are_listed_only_where_named()
    {
        var screens = Path.Combine(root, "landing screens");
        Directory.CreateDirectory(screens);
        File.WriteAllText(Path.Combine(screens, "hero.webp"), "x");
        File.WriteAllText(Path.Combine(screens, "notes.txt"), "x");
        Directory.CreateDirectory(Path.Combine(root, "manuals"));
        File.WriteAllText(Path.Combine(root, "manuals", "admin.pdf"), "x");

        Write("""
            { "paths": { "films": "films" },
              "index": { "extra": [ { "title": { "en": "Screens" }, "folder": "landing screens", "files": "*.webp" } ] },
              "lines": { "customers": {}, "internals": { "index": { "extra": [ { "folder": "manuals" } ] } } } }
            """);

        var tabs = FilmIndex.Build(root).Data["tabs"]!.AsArray();
        var customers = tabs[0]!["extra"]!.AsArray();
        var internals = tabs[1]!["extra"]!.AsArray();

        Assert.Single(customers);
        Assert.Equal("Screens", customers[0]!["title"]!["en"]!.GetValue<string>());
        Assert.Equal(["../landing%20screens/hero.webp"], customers[0]!["files"]!.AsArray().Select(f => f!["url"]!.GetValue<string>()));
        Assert.Single(internals);
        Assert.Equal(["admin.pdf"], internals[0]!["files"]!.AsArray().Select(f => f!["name"]!.GetValue<string>()));
    }

    /// <summary>
    /// Why: "files": null in "index.extra" is no list; the page is still written, without that folder,
    /// and says why, instead of failing on the whole index.
    /// </summary>
    [Fact]
    public void Extra_files_written_as_null_leave_the_folder_out_and_say_so()
    {
        Directory.CreateDirectory(Path.Combine(root, "manuals"));
        File.WriteAllText(Path.Combine(root, "manuals", "admin.pdf"), "x");
        Write("""
            { "paths": { "films": "films" }, "index": { "extra": [ { "folder": "manuals", "files": null } ] } }
            """);

        var page = FilmIndex.Write(root);

        Assert.Empty(page.Data["tabs"]![0]!["extra"]!.AsArray());
        Assert.Contains(page.Warnings, w => w.Contains("\"files\": null", StringComparison.Ordinal) && w.Contains("manuals", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: the search goes through narration down to the sentence and opens the film where the step
    /// starts, so the page has to carry every step's chapter, every sentence and its start — written
    /// so that no title or sentence can close the script it is in.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_page_carries_narration_and_start_times_for_the_search()
    {
        Write("""{ "paths": { "films": "films" }, "index": { "title": { "en": "Films </script><b>" } } }""");
        Film("invoice", "en", line: null, number: "01");

        var page = FilmIndex.Write(root);
        var steps = Version(page)["steps"]!.AsArray();

        Assert.Equal("Open the invoices.", steps[0]!["narration"]![0]!.GetValue<string>());
        Assert.Equal("Start", steps[0]!["chapter"]!.GetValue<string>());
        Assert.Equal(3000, steps[0]!["startMs"]!.GetValue<int>());
        Assert.True(page.Data["search"]!.GetValue<bool>());

        var html = File.ReadAllText(page.Path);
        Assert.Equal(2, html.Split("</script>").Length - 1);
        Assert.Contains("Open the invoices.", html, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: Cueline keeps the page up to date after every cut, but only for a project that asks for one
    /// with "index" — a project that changed nothing in cueline.json gets no new file — and
    /// --renew-index writes it once for a project that did not ask.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_page_is_refreshed_after_films_only_when_asked_for()
    {
        Write("""{ "paths": { "films": "films" } }""");
        Film("invoice", "en", line: null, number: null);
        var page = Path.Combine(root, "films", "index.html");

        FilmIndex.AfterFilms(root, TextWriter.Null);
        Assert.False(File.Exists(page));

        Assert.Equal(0, FilmIndex.Renew(0, ["--renew-index"], root));
        Assert.True(File.Exists(page));
        File.Delete(page);

        Write("""{ "paths": { "films": "films" }, "index": { "path": "out/films.html" } }""");

        FilmIndex.AfterFilms(root, TextWriter.Null);
        Assert.True(File.Exists(Path.Combine(root, "out", "films.html")));

        File.Delete(Path.Combine(root, "out", "films.html"));
        using var said = new StringWriter();
        Assert.Equal(0, FilmIndex.Run([], Path.Combine(root, "films"), said));
        Assert.True(File.Exists(Path.Combine(root, "out", "films.html")));
        Assert.Contains("1 film(s)", said.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the people who look after the films asked for a way from the page to the folder a film or
    /// a material lies in. A page cannot start Explorer, so it is a link to the folder itself, ending in
    /// a slash so a browser lists it — off unless "index.show.folders" turns it on, so pages of projects
    /// that did not ask stay as they were.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Folders_are_linked_only_when_asked_for()
    {
        Directory.CreateDirectory(Path.Combine(root, "manuals"));
        File.WriteAllText(Path.Combine(root, "manuals", "admin.pdf"), "x");
        Film("invoice", "en", line: null, number: null);

        Write("""{ "paths": { "films": "films" }, "index": { "extra": [ { "folder": "manuals" } ] } }""");
        var plain = FilmIndex.Build(root);
        Assert.Null(Version(plain)["folder"]);
        Assert.Null(plain.Data["tabs"]![0]!["extra"]![0]!["open"]);
        Assert.False(plain.Data["tabs"]![0]!["show"]!["folders"]!.GetValue<bool>());

        Write("""{ "paths": { "films": "films" }, "index": { "show": { "folders": true }, "extra": [ { "folder": "manuals" } ] } }""");
        var page = FilmIndex.Build(root);
        Assert.Equal("invoice/en/", Version(page)["folder"]!.GetValue<string>());
        Assert.Equal("../manuals/", page.Data["tabs"]![0]!["extra"]![0]!["open"]!.GetValue<string>());
        Assert.True(page.Data["tabs"]![0]!["show"]!["folders"]!.GetValue<bool>());
    }

    private static JsonNode Version(IndexPage page) => page.Data["tabs"]![0]!["films"]![0]!["languages"]!["en"]!;

    private static StepsDocument Steps() => StepsFile.ToDocument(StoryReader.Read(typeof(Invoice)));

    /// <summary>A film as a cut leaves it — the files and the manifest — in the default layout under films/.</summary>
    /// <summary>
    /// Why: two cuts of one film look the same on the page, and only the day it was made tells an old
    /// one from a new one. The cut writes the day; a manifest written before that
    /// takes it from the oldest file the cut left, never from the film, which <c>cueline poster</c> rewrites.
    /// </summary>
    [Fact]
    public void Every_film_shows_the_day_it_was_made()
    {
        Write("""{ "paths": { "films": "films" }, "index": {} }""");
        Film("invoice", "en", line: null, number: "01");

        Assert.Equal(DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Version(FilmIndex.Write(root))["made"]!.GetValue<string>());

        var folder = Path.Combine(root, "films", "invoice", "en");
        var manifest = Path.Combine(folder, "invoice-en.film.json");
        Json.Write(FilmManifest.TryRead(manifest)! with { Made = null }, folder, "invoice-en.film.json");
        File.SetLastWriteTime(Path.Combine(folder, "invoice-en.vtt"), new DateTime(2026, 11, 27, 18, 0, 0));
        File.SetLastWriteTime(Path.Combine(folder, "invoice-en.mp4"), new DateTime(2026, 11, 28, 10, 0, 0));

        Assert.Equal("2026-11-27", Version(FilmIndex.Write(root))["made"]!.GetValue<string>());
    }

    private void Film(string slug, string language, string? line, string? number, string? variant = null)
    {
        var folder = Path.Combine(root, "films", slug, language);
        var name = $"{slug}-{language}";
        Directory.CreateDirectory(Path.Combine(folder, "frames"));

        foreach (var file in new[] { $"{name}.mp4", $"{name}.vtt", $"{name}.poster.png", $"{name}.vertical.mp4", "guide.html", "frames/step-01.png" })
            File.WriteAllText(Path.Combine(folder, file), "x");

        var plan = new FilmPlan(
            [new FilmSegment(1, 0, 9000)],
            [new PlacedClip(1, "a.wav", 3000, 1000, "Open the invoices.")],
            [new StepFrame(1, 3500), new StepFrame(2, 6100), new StepFrame(3, 8600)],
            12000);
        var steps = Steps() with { Slug = slug };

        FilmManifests.Write(plan, steps, language, line, number, null, folder, name, GuideFiles.Default, [SocialFormat.Vertical]);

        if (variant is not null)
        {
            File.WriteAllText(Path.Combine(folder, $"{name}-{variant}.mp4"), "x");
            FilmManifests.Write(plan, steps, language, line, number, variant, folder, $"{name}-{variant}", null, []);
        }
    }

    private void Write(string json) => File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);

    /// <summary>
    /// Why: found by rendering a real project end to end. A story whose films are not named by number
    /// showed its place in its line on its title card ("01") but its manifest had no number, so the
    /// index showed the film without the number its own card shows. The manifest takes the number the
    /// cards show; the line is still counted only when a card is drawn or the name needs it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_manifest_shows_the_number_the_cards_show()
    {
        var counted = 0;
        Task<string> Count(string number)
        {
            counted++;
            return Task.FromResult(number);
        }

        var carded = new ProjectConfig { Look = new LookEntry { Bumper = new BumperEntry { Seconds = 2 } } };
        var plain = new ProjectConfig();

        Assert.Equal("01", await Cut.ShownNumberAsync(null, carded, () => Count("01")));
        Assert.Null(await Cut.ShownNumberAsync(null, carded, () => Count(string.Empty)));
        Assert.Equal(2, counted);

        Assert.Null(await Cut.ShownNumberAsync(null, plain, () => Count("01")));
        Assert.Equal("07", await Cut.ShownNumberAsync("07", carded, () => Count("01")));
        Assert.Null(await Cut.ShownNumberAsync(string.Empty, carded, () => Count("01")));
        Assert.Equal(2, counted);
    }

    /// <summary>
    /// Why: found by rendering a real project end to end. A story moved in its line and only cut
    /// again (not recorded again) is numbered by where it stands now, but its manifest keeps the Order
    /// it was recorded with — so the page listed "02" before "01". Films stand in the order of the
    /// numbers they show, then by Order.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Films_stand_in_the_order_of_the_numbers_they_show()
    {
        Write("""{ "paths": { "films": "films" } }""");

        var plan = new FilmPlan([new FilmSegment(1, 0, 9000)], [], [new StepFrame(1, 3500)], 12000);

        foreach (var (slug, order, number) in new[] { ("moved", 1, "02"), ("stayed", 2, "01"), ("loose", 0, (string?)null) })
        {
            var folder = Path.Combine(root, "films", slug, "en");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, $"{slug}-en.mp4"), "x");
            FilmManifests.Write(plan, Steps() with { Slug = slug, Order = order }, "en", null, number, null, folder, $"{slug}-en", null, []);
        }

        var films = FilmIndex.Build(root).Data["tabs"]![0]!["films"]!.AsArray();

        Assert.Equal(["stayed", "moved", "loose"], films.Select(f => f!["slug"]!.GetValue<string>()));
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}

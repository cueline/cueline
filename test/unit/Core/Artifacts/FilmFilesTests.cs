using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>What a finished film is called and where it goes ("paths.film"), and its {number} in its line.</summary>
public sealed class FilmFilesTests : IDisposable
{
    private readonly TempFolder root = new();

    /// <summary>
    /// Why: backward compatibility. A project that does not write "paths.film" must get its films
    /// exactly where they have always been — films/&lt;slug&gt;/&lt;lang&gt;/&lt;slug&gt;-&lt;lang&gt; — the
    /// same folder and name the cut has always used.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_default_pattern_puts_films_where_they_have_always_been()
    {
        Directory.CreateDirectory(root);
        var paths = ProjectPaths.Defaults(root);

        foreach (var number in new string?[] { null, "", "07" })
        {
            var film = FilmFiles.For(paths, null, StorySlug.Parse("adding-a-pet"), Language.Parse("pl"), number);

            Assert.Equal(ProjectRoot.FilmFolderFor("adding-a-pet", "pl", root), film.Folder);
            Assert.Equal(ProjectRoot.FilmNameFor("adding-a-pet", "pl"), film.Name);
        }

        Assert.Equal(
            new FilmFile(Path.Combine(paths.Films, "a", "en"), "a-en"),
            FilmFiles.For(paths, FilmFiles.DefaultPattern, StorySlug.Parse("a"), Language.Parse("en"), null));
    }

    /// <summary>
    /// Why: a pattern with {number} names films in the order they are watched — 01-intro, 02-pets — and
    /// a story with no number must not leave a hanging separator ("-intro") in its name.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_pattern_places_the_number_and_leaves_it_out_cleanly_when_there_is_none()
    {
        Directory.CreateDirectory(root);
        var paths = ProjectPaths.Defaults(root);

        var numbered = FilmFiles.For(paths, "{lang}/{number}-{slug}", StorySlug.Parse("intro"), Language.Parse("en"), "01");
        Assert.Equal(Path.Combine(paths.Films, "en"), numbered.Folder);
        Assert.Equal("01-intro", numbered.Name);

        Assert.Equal("intro", FilmFiles.For(paths, "{lang}/{number}-{slug}", StorySlug.Parse("intro"), Language.Parse("en"), "").Name);
        Assert.Equal("intro-en", FilmFiles.For(paths, "{slug}-{lang}_{number}", StorySlug.Parse("intro"), Language.Parse("en"), null).Name);
        Assert.Equal(Path.Combine(paths.Films, "en", "intro"), FilmFiles.For(paths, "{lang}/{number}{slug}/{slug}", StorySlug.Parse("intro"), Language.Parse("en"), null).Folder);
    }

    /// <summary>
    /// Why: a pattern that cannot name films apart — no {slug} or no {lang} — or that leaves the films
    /// folder, or names a placeholder that does not exist, would overwrite films or write them
    /// somewhere nobody looks. It is refused with what it should be.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_pattern_that_cannot_name_films_apart_is_refused()
    {
        foreach (var pattern in new[] { "", "{slug}", "{lang}/film", "../{slug}-{lang}", "/{slug}/{lang}", "{slug}/{lang}/{title}", "{slug}//{lang}" })
        {
            var error = Assert.Throws<ProjectConfigException>(() => FilmFiles.Check(pattern));
            Assert.Contains("\"paths.film\"", error.Message, StringComparison.Ordinal);
        }

        FilmFiles.Check(FilmFiles.DefaultPattern);
        FilmFiles.Check("{lang}/{number}-{slug}");
    }

    /// <summary>
    /// Why: {number} is the story's place in its line — the line's stories ordered by Order, ties by
    /// slug — not the Order itself, so Order can leave gaps (10, 20, 130) and the films are still
    /// 01, 02, 03 …; zero-padded to two digits, three from a hundred stories, so films sort as they are
    /// numbered; a story with no Order (0) has no number. (Rewritten on
    /// 2026-11-12: it first held the Order itself, which the agreed design does not.)
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Numbers_a_line_from_its_orders_two_digits_at_least()
    {
        var short_ = StoryNumbering.ByPosition([("d", 130), ("a", 10), ("c", 0), ("b", 20), ("e", 20)]);

        Assert.Equal("01", short_["a"]);
        Assert.Equal("02", short_["b"]);
        Assert.Equal("03", short_["e"]);
        Assert.Equal("04", short_["d"]);
        Assert.Equal("", short_["c"]);

        var long_ = StoryNumbering.ByPosition(Enumerable.Range(1, 120).Select(i => ($"s{i}", i * 10)));

        Assert.Equal("001", long_["s1"]);
        Assert.Equal("120", long_["s120"]);
        Assert.Equal(2, StoryNumbering.WidthFor([]));
        Assert.Equal("", StoryNumbering.Format(-1, 2));
    }

    public void Dispose() => root.Dispose();
}

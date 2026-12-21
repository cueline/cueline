using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// "What's new" films: which stories and chapters a release is made of, where each lies in its film,
/// and how the stretches are joined.
/// </summary>
public sealed class WhatsNewTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"cueline-whatsnew-{Guid.NewGuid():N}");

    public WhatsNewTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is not worth failing a test over.
        }
    }

    /// <summary>
    /// Why: stories marked with a release have to combine into one "What's new" film
    /// without marketing work. A story is marked with [CuelineStory(Since = ...)], one new chapter with
    /// .Since(...) on the step that opens it; both reach steps.json.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_release_is_marked_on_a_story_or_on_the_step_that_opens_a_chapter()
    {
        var whole = StoryReader.Read(typeof(NewStory));
        var partly = StoryReader.Read(typeof(OldStoryWithNewChapter));

        Assert.Equal("2.4", whole.Since);
        Assert.Null(partly.Since);
        Assert.Equal("2.4", partly.Steps[1].Step.SinceVersion);

        Assert.Contains("\"since\": \"2.4\"", StepsFile.ToJson(whole));
        Assert.Contains("\"since\": \"2.4\"", StepsFile.ToJson(partly));
        Assert.DoesNotContain("since", StepsFile.ToJson(StoryReader.Read(typeof(Untouched))));
    }

    /// <summary>
    /// Why: --lang and the project's languages are already canonical (pt-BR), as the stories' languages
    /// and their films are; written another way the release would find nothing said in them.
    /// </summary>
    [Fact]
    public void A_release_is_made_in_the_languages_as_written()
    {
        Assert.Equal(["pt-BR"], WhatsNew.Spoken(["en", "pl"], Language.Parse("pt-BR")).Select(l => l.Value));
        Assert.Equal(["en", "pt-BR"], WhatsNew.Spoken(["en", "pt-BR"], null).Select(l => l.Value));
    }

    /// <summary>
    /// Why: a film's files are told apart by what follows the first '.', so the version's dots become
    /// hyphens and the release's film has a name the film rules accept.
    /// </summary>
    [Theory]
    [InlineData("2.4", "whats-new-2-4")]
    [InlineData("2.0.0-preview.1", "whats-new-2-0-0-preview-1")]
    public void A_version_names_a_film_the_film_rules_accept(string version, string expected)
    {
        var slug = WhatsNew.SlugFor(version);

        Assert.Equal(expected, slug);
        Assert.Null(StorySlug.Problem(slug));
    }

    /// <summary>
    /// Why: a chapter is what a release film is cut at and what the release notes can name, so a mark
    /// on a step that opens none is refused when the story is read — not after a render.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_release_mark_on_a_step_that_opens_no_chapter_is_refused()
    {
        var error = Assert.Throws<CuelineException>(() => StoryReader.Read(typeof(MarkWithoutChapter)));

        Assert.Contains("opens no chapter", error.Message);
        Assert.Throws<ArgumentException>(() => Step.Still().Since(" "));
    }

    /// <summary>
    /// Why: the release film's order is the catalogue's — stories by their order, then their slug — and
    /// within a story either all of it, when it is new as a whole, or each new chapter in turn. Stories
    /// of other releases stay out.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Takes_what_is_new_in_the_release_in_catalogue_order()
    {
        var parts = WhatsNew.Select(
            [StoryReader.Read(typeof(OldStoryWithNewChapter)), StoryReader.Read(typeof(NewStory)), StoryReader.Read(typeof(Untouched))],
            "2.4");

        Assert.Equal(2, parts.Count);
        Assert.Equal("new", parts[0].Story.Slug);
        Assert.Null(parts[0].Step);
        Assert.Equal("old-story-with-new-chapter", parts[1].Story.Slug);
        Assert.Equal(2, parts[1].Step!.Number);
        Assert.Empty(WhatsNew.Select([StoryReader.Read(typeof(NewStory))], "2.5"));
    }

    /// <summary>
    /// Why: a whole story goes in without its end slate (the release film has its own at the end), and a
    /// chapter is the stretch its own chapter covers in the finished film — matched by the title the film
    /// shows. A chapter the film does not have is reported and left out, not guessed at.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_each_part_in_its_finished_film()
    {
        IReadOnlyList<(string, int, int)> chapters = [("Intro", 0, 9000), ("Music", 9000, 20_000), ("Outro", 20_000, 30_000)];

        Assert.Equal((0, 27_000), WhatsNew.Range(chapters, null, 30_000, 3000));
        Assert.Equal((9000, 20_000), WhatsNew.Range(chapters, "Music", 30_000, 3000));
        Assert.Equal((20_000, 27_000), WhatsNew.Range(chapters, "Outro", 30_000, 3000));
        Assert.Null(WhatsNew.Range(chapters, "Missing", 30_000, 3000));
    }

    /// <summary>
    /// Why: two chapters of one title ("Summary" twice) must not both cut the first one; the part takes
    /// the chapter of that title that its own step opens, counted in the story's order.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Tells_two_chapters_of_one_title_apart()
    {
        IReadOnlyList<(string, int, int)> chapters = [("Summary", 0, 9000), ("Music", 9000, 20_000), ("Summary", 20_000, 30_000)];

        Assert.Equal((0, 9000), WhatsNew.Range(chapters, "Summary", 30_000, 0));
        Assert.Equal((20_000, 30_000), WhatsNew.Range(chapters, "Summary", 30_000, 0, occurrence: 1));
    }

    /// <summary>
    /// Why: a whole story goes in without the end slate it was cut with. Its length is read from the
    /// film itself — the cutter writes it there — so changing look.outro later neither leaves an old
    /// slate in the middle of a release film nor cuts real content off a story.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_end_slate_the_film_was_cut_with_from_the_film()
    {
        Assert.Equal(1500, FilmProbe.ReadTrail($"{Cutter.TrailTag}1500\n"));
        Assert.Equal(0, FilmProbe.ReadTrail("made by someone else"));
        Assert.Equal(0, FilmProbe.ReadTrail(string.Empty));
    }

    /// <summary>
    /// Why: the release names a folder that is emptied before the film is written, so a name with a
    /// separator or ".." in it must be refused rather than followed out of the films folder.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("2.4", true)]
    [InlineData("3.0-beta_1", true)]
    [InlineData("../2.4", false)]
    [InlineData("2..4", false)]
    [InlineData("2/4", false)]
    [InlineData("2\\4", false)]
    [InlineData("", false)]
    public void Names_a_folder_only_after_a_plain_release(string version, bool accepted)
        => Assert.Equal(accepted, WhatsNew.IsRelease(version));

    /// <summary>
    /// Why: the chapters are read out of the finished film by ffprobe; its JSON gives seconds as text.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_chapters_ffprobe_finds_in_a_film()
    {
        var chapters = FilmProbe.ReadChapters(
            """{ "chapters": [ { "start_time": "0.000000", "end_time": "9.000000", "tags": { "title": "Intro" } }, { "start_time": "9.000000", "end_time": "20.5", "tags": { "title": "Zażółć" } } ] }""");

        Assert.Equal([("Intro", 0, 9000), ("Zażółć", 9000, 20_500)], chapters);
        Assert.Empty(FilmProbe.ReadChapters("{}"));
    }

    /// <summary>
    /// Why: concat joins what it is given end to end, so every stretch has to come out exactly its own
    /// length in picture and in sound; a stretch with no sound gets silence of its length, opened after
    /// every film so the graph's input numbers match what is opened.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Joins_every_stretch_at_its_own_length_with_silence_where_it_has_no_sound()
    {
        var pieces = new[]
        {
            new CompilationPiece("intro.mp4", 0, 6000),
            new CompilationPiece("a.mp4", 9000, 20_000, HasAudio: true),
            new CompilationPiece("outro.png", 0, 3000, Still: true),
        };
        var join = new Compilation(new CutOptions { Width = 1280, Height = 720 });

        var inputs = join.Inputs(pieces);
        var graph = join.Filters(pieces);

        Assert.Equal(5, inputs.Count(a => a == "-i"));
        Assert.Contains("-loop", inputs);
        Assert.Contains("anullsrc=r=48000:cl=mono", inputs);
        Assert.Contains("[1:v]trim=start=9:end=20,setpts=PTS-STARTPTS,fps=30,", graph);
        Assert.Contains("tpad=stop_mode=clone:stop_duration=11,trim=duration=11[v1]", graph);
        Assert.Contains("[1:a]atrim=start=9:end=20,asetpts=PTS-STARTPTS,aresample=48000,aformat=channel_layouts=mono,apad,atrim=duration=11[a1]", graph);
        Assert.Contains("[3:a]atrim=duration=6,asetpts=PTS-STARTPTS[a0]", graph);
        Assert.Contains("[4:a]atrim=duration=3,asetpts=PTS-STARTPTS[a2]", graph);
        Assert.EndsWith("[v0][a0][v1][a1][v2][a2]concat=n=3:v=1:a=1[video][audio]", graph);
    }

    /// <summary>
    /// Why: the release film's subtitles are its parts' own — every cue inside a stretch, moved to where
    /// that stretch now starts and cut at its edges — so nothing is said twice or out of step.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Carries_each_parts_subtitles_to_where_it_now_starts()
    {
        var vtt = Path.Combine(folder, "a.vtt");
        File.WriteAllText(vtt, "WEBVTT\n\n00:00:01.000 --> 00:00:03.000\nBefore.\n\n00:00:08.500 --> 00:00:10.000\nAcross the start.\n\n00:00:12.000 --> 00:00:13.000\nInside.\n\n00:00:21.000 --> 00:00:22.000\nAfter.\n");

        var text = Compilation.Subtitles(
        [
            new CompilationPiece("intro.mp4", 0, 6000),
            new CompilationPiece("a.mp4", 9000, 20_000, HasAudio: true, Subtitles: vtt),
        ]);

        Assert.Equal(
            "WEBVTT\n\n00:00:06.000 --> 00:00:07.000\nAcross the start.\n\n00:00:09.000 --> 00:00:10.000\nInside.\n",
            text);
    }

    /// <summary>
    /// Why: a release is written by hand on every story and step, and "2.4-Beta" on one and
    /// " 2.4-beta" on another are the same release; a part left out over its spelling is missed by
    /// nobody until the film is out.
    /// </summary>
    [Fact]
    public void A_release_mark_is_matched_whatever_its_case_and_spaces()
    {
        var parts = WhatsNew.Select([Document("a", since: " 2.4-Beta ")], "2.4-beta");

        Assert.Null(Assert.Single(parts).Step);
    }

    [Fact]
    public void Stories_of_one_order_go_in_by_their_slug()
    {
        var parts = WhatsNew.Select([Document("b", since: "2.4"), Document("B", since: "2.4"), Document("a", since: "2.4")], "2.4");

        Assert.Equal(["B", "a", "b"], parts.Select(p => p.Story.Slug));
    }

    /// <summary>
    /// Why: a story new as a whole goes in once, whole; its chapters marked with the same release are
    /// inside it already and would otherwise be shown twice.
    /// </summary>
    [Fact]
    public void A_story_new_as_a_whole_goes_in_once_however_many_of_its_chapters_are_marked()
    {
        var parts = WhatsNew.Select([Document("a", since: "2.4", Chapter(1, "One", "2.4"), Chapter(2, "Two", "2.4"))], "2.4");

        Assert.Null(Assert.Single(parts).Step);
    }

    [Fact]
    public void Every_new_chapter_of_an_older_story_goes_in_in_the_storys_order()
    {
        var parts = WhatsNew.Select(
            [Document("a", since: "2.3", Chapter(1, "One", "2.4"), Chapter(2, "Two", null), Chapter(3, "Three", "2.4"), Chapter(null, "Unnumbered", "2.4"))],
            "2.4");

        Assert.Equal([1, 3], parts.Select(p => p.Step!.Number));
    }

    /// <summary>
    /// Why: a story's end slate is left out of what is cut, but a slate as long as the film — or longer,
    /// after look.outro changed — must not leave a stretch of no length or less, which ffmpeg refuses.
    /// </summary>
    [Fact]
    public void A_whole_film_is_never_cut_shorter_than_a_millisecond()
    {
        Assert.Equal((0, 1), WhatsNew.Range([], null, 3000, 5000));
        Assert.Equal((0, 3000), WhatsNew.Range([], null, 3000, -500));
    }

    /// <summary>
    /// Why: the last chapter runs to its own end, and no chapter runs into the end slate; one that lies
    /// wholly in the slate has nothing of its own left and is reported rather than cut empty.
    /// </summary>
    [Fact]
    public void No_chapter_runs_into_the_end_slate()
    {
        IReadOnlyList<(string, int, int)> chapters = [("Intro", 0, 5000), ("Music", 5000, 9000), ("Credits", 8500, 10_000)];

        Assert.Equal((5000, 8000), WhatsNew.Range([("Intro", 0, 5000), ("Music", 5000, 9000)], "Music", 10_000, 2000));
        Assert.Null(WhatsNew.Range(chapters, "Credits", 10_000, 2000));
    }

    /// <summary>
    /// Why: the chapter is found by the title the film shows, exactly; a chapter whose title changed
    /// case, or a second one of a title the film has once, is not there and is reported.
    /// </summary>
    [Fact]
    public void A_chapter_is_found_only_by_its_exact_title_and_place()
    {
        IReadOnlyList<(string, int, int)> chapters = [("Music", 0, 9000)];

        Assert.Null(WhatsNew.Range(chapters, "music", 9000, 0));
        Assert.Null(WhatsNew.Range(chapters, "Music", 9000, 0, occurrence: 1));
    }

    /// <summary>
    /// Why: which of a film's chapters of one title a part is depends on the chapters of that title
    /// before its own step, in its language, as the viewer reads them — not on other titles, other
    /// languages or the steps after it.
    /// </summary>
    [Fact]
    public void Counts_the_chapters_of_the_same_title_before_its_own()
    {
        var story = Document(
            "a",
            since: null,
            Chapter(1, "Summary", null),
            Chapter(2, "Music", null),
            new StepEntry(3, "action", new Dictionary<string, LineEntry> { ["pl"] = new("Summary", ["Trzy."]) }),
            Chapter(4, "Summary", "2.4"),
            Chapter(5, "Summary", null));
        var part = Assert.Single(WhatsNew.Select([story], "2.4"));

        Assert.Equal(1, WhatsNew.Occurrence(part, "en", Pronunciation.None));
        Assert.Equal(0, WhatsNew.Occurrence(part with { Step = new ReleaseStep(1, story.Steps[0]) }, "en", Pronunciation.None));
    }

    /// <summary>
    /// Why: each part's chapter starts where the part now starts in the release film, but the slate
    /// belongs to the first one — a chapter of its own would last its few seconds, and YouTube refuses
    /// a chapter under ten.
    /// </summary>
    [Fact]
    public void The_slate_belongs_to_the_first_chapter_and_each_other_starts_where_its_part_does()
    {
        var chapters = WhatsNew.Chapters(
            [("One", new CompilationPiece("a.mp4", 1000, 21_000)), ("Two", new CompilationPiece("b.mp4", 0, 15_000)), ("Three", new CompilationPiece("c.mp4", 0, 12_000))],
            introMs: 6000);

        Assert.Equal([new FilmChapter("One", 0), new FilmChapter("Two", 26_000), new FilmChapter("Three", 41_000)], chapters);
    }

    /// <summary>
    /// Why: the slate names the release in the film's language where Cueline knows the words, the
    /// project's own heading where it wrote one, and English otherwise.
    /// </summary>
    [Fact]
    public void The_slate_names_the_release_in_the_films_language()
    {
        var own = new Dictionary<string, string> { ["de"] = " Neu in {version} " };

        Assert.Equal("Nowości w wersji {version}", Agenda.Heading(null, Agenda.DefaultWhatsNewHeadings, "pl"));
        Assert.Equal("Neu in {version}", Agenda.Heading(own, Agenda.DefaultWhatsNewHeadings, "de"));
        Assert.Equal("What's new in {version}", Agenda.Heading(own, Agenda.DefaultWhatsNewHeadings, "ja"));
    }

    private static StepsDocument Document(string slug, string? since, params StepEntry[] steps)
        => new("1", slug, 0, 0, false, ["en", "pl"], new Dictionary<string, string> { ["en"] = slug }, steps, Since: since);

    private static StepEntry Chapter(int? n, string title, string? since)
        => new(n, "action", new Dictionary<string, LineEntry> { ["en"] = new(title, ["Said."]) }, Since: since);

    [CuelineStory(Slug = "new", Since = "2.4", Order = 1)]
    private sealed class NewStory
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Brand new").Cue("en", "One."),
        ];
    }

    [CuelineStory(Order = 2)]
    private sealed class OldStoryWithNewChapter
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Old").Cue("en", "One."),
            Step.Still().Chapter("en", "Music").Since("2.4").Cue("en", "Two."),
            Step.Still().Cue("en", "Three."),
        ];
    }

    private sealed class Untouched
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Old").Cue("en", "One."),
        ];
    }

    private sealed class MarkWithoutChapter
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Chapter("en", "Old").Cue("en", "One."),
            Step.Still().Since("2.4").Cue("en", "Two."),
        ];
    }
}

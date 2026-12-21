using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The clips a cut plays and the agendas' lengths, as far as they are decided before any video is
/// filmed or measured; filming and measuring are in the browser tests.
/// </summary>
public sealed class CutClipsTests : IDisposable
{
    private readonly TempFolder _root = new TempFolder().Created();

    public void Dispose() => _root.Dispose();

    /// <summary>
    /// Why: an agenda has no file until the plan exists, but its length goes into the plan: what its
    /// step asked for, or the project's "look.agenda.seconds".
    /// </summary>
    [Fact]
    public async Task An_agenda_lasts_what_its_step_asked_for_or_the_projects_seconds()
    {
        var config = new ProjectConfig { Look = new LookEntry { Agenda = new AgendaLookEntry { Seconds = 4.25 } } };
        var steps = Story(Agenda(1, seconds: 2.5), Agenda(2, seconds: null));

        var (files, lengths) = await CutClips.ClipsAsync(steps, config, _root, Paths(config), TestContext.Current.CancellationToken);

        Assert.Empty(files);
        Assert.Equal(2500, lengths[1]);
        Assert.Equal(4250, lengths[2]);
    }

    /// <summary>
    /// Why: "agenda": null in a variant, a line or a story's setting leaves an agenda step with no
    /// slate to draw; that is said plainly before anything is cut, not found as a crash halfway.
    /// </summary>
    [Fact]
    public async Task An_agenda_step_with_the_agenda_switched_off_is_refused()
    {
        var config = new ProjectConfig { Look = new LookEntry { Agenda = null! } };

        var error = await Assert.ThrowsAsync<RenderException>(
            () => CutClips.ClipsAsync(Story(Agenda(3, seconds: null)), config, _root, Paths(config), TestContext.Current.CancellationToken));

        Assert.Contains("Step 3 of 'story' is Step.Agenda()", error.Message, StringComparison.Ordinal);
        Assert.Contains("\"look.agenda\" is switched off", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public async Task An_agenda_taking_no_time_from_the_project_is_refused(double seconds)
    {
        var config = new ProjectConfig { Look = new LookEntry { Agenda = new AgendaLookEntry { Seconds = seconds } } };

        var error = await Assert.ThrowsAsync<RenderException>(
            () => CutClips.ClipsAsync(Story(Agenda(1, seconds: null)), config, _root, Paths(config), TestContext.Current.CancellationToken));

        Assert.Contains("\"look.agenda.seconds\"", error.Message, StringComparison.Ordinal);
        Assert.Contains("an agenda has to stay up some time", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a clip that is not where its name points is said with the file it was looked for as, and
    /// where a bare name is looked for — not as ffprobe's error about a file it could not open.
    /// </summary>
    [Fact]
    public async Task A_clip_that_is_not_there_is_said_with_where_it_was_looked_for()
    {
        var config = new ProjectConfig();
        var paths = Paths(config);

        var error = await Assert.ThrowsAsync<RenderException>(
            () => CutClips.ClipsAsync(Story(new StepEntry(2, "clip", null, Clip: "promo.mp4")), config, _root, paths, TestContext.Current.CancellationToken));

        Assert.Contains("Step 2 of 'story' plays 'promo.mp4'", error.Message, StringComparison.Ordinal);
        Assert.Contains(paths.Asset("promo.mp4"), error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a clip named with {lang} is a different file in every language, so it is not looked for
    /// until a language is cut — the same name with no language in it is not there at all.
    /// </summary>
    [Fact]
    public async Task A_clip_named_with_lang_is_left_for_each_language()
    {
        var config = new ProjectConfig();

        var (files, lengths) = await CutClips.ClipsAsync(
            Story(new StepEntry(1, "clip", null, Clip: "promo-{lang}.mp4")), config, _root, Paths(config), TestContext.Current.CancellationToken);

        Assert.Empty(files);
        Assert.Empty(lengths);
    }

    /// <summary>
    /// Why: a page per language is filmed with the project's capture settings; asked for without
    /// them, it is refused by name rather than filmed at some size nobody chose.
    /// </summary>
    [Fact]
    public async Task A_page_per_language_with_nothing_to_film_it_with_is_refused()
    {
        var config = new ProjectConfig();
        var paths = Paths(config);
        Directory.CreateDirectory(Path.GetDirectoryName(paths.Asset("board-pl.html"))!);
        File.WriteAllText(paths.Asset("board-pl.html"), "<p>Plansza</p>");

        var error = await Assert.ThrowsAsync<RenderException>(() => CutClips.LanguageClipsAsync(
            Story(new StepEntry(4, "clip", null, Clip: "board-{lang}.html")), paths, "pl", new Dictionary<int, string>(), new Dictionary<int, int>()));

        Assert.Contains("Step 4 of 'story' plays the page 'board-{lang}.html' per language", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: only the clips that asked to be heard are checked for sound, and only once there is a file
    /// to check — a clip left for its language has none yet.
    /// </summary>
    [Fact]
    public async Task Only_clips_that_asked_to_be_heard_and_have_a_file_are_checked_for_sound()
    {
        var steps = Story(
            new StepEntry(1, "clip", null, Clip: "silent.mp4", ClipSound: false),
            new StepEntry(2, "clip", null, Clip: "promo-{lang}.mp4", ClipSound: true));

        var heard = await CutClips.ClipSoundsAsync(steps, new Dictionary<int, string> { [1] = Path.Combine(_root, "silent.mp4") });

        Assert.Empty(heard);
    }

    private ProjectPaths Paths(ProjectConfig config) => ProjectPaths.For(_root, config);

    private static StepsDocument Story(params StepEntry[] steps)
        => new("1", "story", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "Story" }, steps);

    private static StepEntry Agenda(int n, double? seconds) => new(n, "clip", null, ClipSeconds: seconds, Agenda: true);
}

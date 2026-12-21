using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Clip steps — a video or an HTML animation played full-frame in place of the screen, with the
/// step's narration over it — from the story to the filter graph.
/// </summary>
public sealed class ClipTests
{
    /// <summary>
    /// Why: a scenario can use an animation an assistant made and say how to add
    /// it. Step.Clip names the file and, optionally, how much of it to play; it is narrated like any
    /// step and holds no picture of its own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_clip_step_names_its_file_and_is_narrated_like_any_step()
    {
        var step = Step.Clip(" {assets}/intro.webm ", length: TimeSpan.FromSeconds(3)).Cue("en", "Hello.").Chapter("en", "Intro");

        Assert.Equal(StepKind.Clip, step.Kind);
        Assert.Equal("{assets}/intro.webm", step.ClipFile);
        Assert.Equal(3, step.ClipSeconds);
        Assert.Equal(["Hello."], step.CuesFor("en"));
        Assert.False(step.HoldsBeforeActing);
        Assert.Throws<ArgumentException>(() => Step.Clip(""));
        Assert.Throws<ArgumentOutOfRangeException>(() => Step.Clip("a.mp4", length: TimeSpan.FromSeconds(0)));
    }

    /// <summary>
    /// Why: a clip takes a step number like a still, so the narration after it stays on the right steps.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_clip_step_takes_a_step_number()
    {
        var story = StoryReader.Read(typeof(WithClip));

        Assert.Equal([1, null, 2, 3], story.Steps.Select(s => s.Number));
    }

    /// <summary>
    /// Why: the recording has nothing to show for a clip, so a filmed run must not sit through its
    /// sentence on a frozen screen — the renderer splices the clip in and the narration goes over it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_clip_step_spends_no_time_in_the_recording()
    {
        var options = new PlayOptions { Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(5000) } };

        var timeline = await new PagelessStage().PlayAsync([Step.Clip("intro.mp4").Cue("en", "Long sentence.")], options);

        var step = Assert.Single(timeline.Steps);
        Assert.InRange(step.EndMs - step.StartMs, 0, 500);
    }

    /// <summary>
    /// Why: the clip goes where its step stands — between the stretch before it and the one after —
    /// and its placeholder moment in the recording comes out, so nothing of the screen is shown twice.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Splices_the_clip_in_where_its_step_stands()
    {
        var plan = Build(clipMs: new Dictionary<int, int> { [2] = 4000 });

        Assert.Equal(3, plan.Segments.Count);
        Assert.Equal(new FilmSegment(1, 0, 2000), plan.Segments[0]);
        Assert.Equal(new FilmSegment(1, 0, 4000, Clip: "intro.mp4", ClipStep: 2), plan.Segments[1]);
        Assert.Equal(new FilmSegment(1, 2010, 4000), plan.Segments[2]);
        Assert.Equal(2000 + 4000 + 1990, plan.DurationMs);
    }

    /// <summary>
    /// Why: a clip shorter than its sentence must not cut the narrator off; it holds its last frame
    /// until the sentence is over, with a breath after. A longer clip plays to its end.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Lasts_the_longer_of_the_clip_and_what_is_said_over_it()
    {
        var voice = Voice(stepTwoMs: 6000);

        Assert.Equal(6000 + FilmPlan.ClipTailMs, Build(new Dictionary<int, int> { [2] = 4000 }, voice).Segments[1].DurationMs);
        Assert.Equal(9000, Build(new Dictionary<int, int> { [2] = 9000 }, voice).Segments[1].DurationMs);
        Assert.Equal(FilmPlan.DefaultClipMs, Build().Segments[1].DurationMs);
    }

    /// <summary>
    /// Why: the clip step's sentence starts with the clip, and the steps after it are pushed back by
    /// the clip's length — otherwise their narration lands over the clip.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Starts_the_clip_s_sentence_with_the_clip_and_pushes_the_rest_back()
    {
        var plan = Build(new Dictionary<int, int> { [2] = 4000 }, Voice(stepTwoMs: 1000));

        Assert.Equal(2000, plan.Clips.Single(c => c.N == 2).AtMs);
        Assert.Equal(6000, plan.Clips.Single(c => c.N == 3).AtMs);
        Assert.Equal(4000, plan.Frames.Single(f => f.N == 2).AtMs);
    }

    /// <summary>
    /// Why: a clip is played from its start at the film's rate, held on its last frame for as long as
    /// the step needs more, cut to exactly the planned length and brought to the film's size — or
    /// concat refuses it beside the recording.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Cuts_the_clip_to_its_planned_length_holding_its_last_frame()
    {
        var plan = Build(new Dictionary<int, int> { [2] = 4000 });
        var cutter = new Cutter(new CutOptions { ClipFiles = new Dictionary<int, string> { [2] = "intro.mp4" } });

        var graph = cutter.Filters(plan, new Dictionary<int, int> { [1] = 0 });

        Assert.Contains(
            "[1:v]setpts=PTS-STARTPTS,fps=30,tpad=stop_mode=clone:stop_duration=4,trim=duration=4,setpts=PTS-STARTPTS," +
            "scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2,setsar=1[v1]",
            graph);
        Assert.Contains("[v0][v1][v2]concat=n=3:v=1:a=0[joined]", graph);
        Assert.Contains("[0:v]trim=start=2.01:end=4", graph);
    }

    /// <summary>
    /// Why: the clip's file is resolved by the command that cuts; a clip in the plan with no file is
    /// a bug and must say so instead of handing ffmpeg a wrong input.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_a_clip_nobody_said_where_to_find()
        => Assert.Throws<RenderException>(() => new Cutter().LayerInputs(Build()));

    /// <summary>
    /// Why: a film can play another, finished film with its own sound ("show the
    /// effect, play that film"). Step.Clip(…, sound: true) asks for the clip's sound; a page is filmed
    /// without sound, so asking for it there is refused at once, and steps.json carries the request only
    /// when it was made, so every story without it writes the file it always did.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_clip_can_ask_for_its_own_sound_and_a_page_cannot()
    {
        Assert.True(Step.Clip("film.mp4", sound: true).ClipSound);
        Assert.False(Step.Clip("film.mp4").ClipSound);
        Assert.Throws<ArgumentException>(() => Step.Clip("intro.html", sound: true));

        var steps = Cueline.Artifacts.StepsFile.ToDocument(StoryReader.Read(typeof(WithSound)));

        Assert.Equal([true, null], steps.Steps.Select(s => s.ClipSound));
    }

    /// <summary>
    /// Why: a clip that asked to be heard is heard exactly where its picture plays and for exactly as
    /// long — its own input, the one its picture was opened as — mixed with the narration; a clip that
    /// did not ask is never asked for sound, which a silent video does not have and ffmpeg would refuse.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Lays_a_heard_clip_s_sound_where_it_plays_and_leaves_silent_clips_silent()
    {
        var plan = Build(new Dictionary<int, int> { [2] = 4000 });

        var heard = new Cutter(new CutOptions
        {
            ClipFiles = new Dictionary<int, string> { [2] = "film.mp4" },
            ClipSounds = new HashSet<int> { 2 },
        }).Filters(plan, new Dictionary<int, int> { [1] = 0 });

        Assert.Contains("[1:a]atrim=duration=4,asetpts=PTS-STARTPTS,aresample=48000,adelay=delays=2000:all=1[clipsound2]", heard);
        Assert.Contains("[clipsound2]amix=inputs=1:duration=longest:normalize=0,apad[audio]", heard);

        var silent = new Cutter(new CutOptions { ClipFiles = new Dictionary<int, string> { [2] = "film.mp4" } })
            .Filters(plan, new Dictionary<int, int> { [1] = 0 });

        Assert.DoesNotContain("[1:a]", silent);
    }

    /// <summary>
    /// Why: a film made once per language plays another film in the same language — the Polish tutorial
    /// plays the Polish film of the story it is about — so a clip named with {lang} is found for each
    /// language when that language is cut, and a missing one names the language and the file. A story
    /// without such a clip keeps the clips it had.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_clip_named_with_lang_is_found_for_each_language()
    {
        var root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var paths = Cueline.Artifacts.ProjectPaths.For(root, new Cueline.Artifacts.ProjectConfig());
            var files = new Dictionary<int, string> { [1] = "same.mp4" };
            var lengths = new Dictionary<int, int> { [1] = 1000 };

            var same = new StepsDocument("1", "story", 0, 0, true, ["en", "pl"], new Dictionary<string, string> { ["en"] = "Story" },
                [new StepEntry(1, "clip", null, Clip: "same.mp4")]);
            var (keptFiles, keptLengths) = await Cueline.Cli.Commands.Cut.LanguageClipsAsync(same, paths, "pl", files, lengths);
            Assert.Same(files, keptFiles);
            Assert.Same(lengths, keptLengths);

            var perLanguage = new StepsDocument("1", "story", 0, 0, true, ["en", "pl"], new Dictionary<string, string> { ["en"] = "Story" },
                [new StepEntry(1, "clip", null, Clip: "{root}/promo-{lang}.mp4", ClipSound: true)]);
            var missing = await Assert.ThrowsAsync<RenderException>(() => Cueline.Cli.Commands.Cut.LanguageClipsAsync(perLanguage, paths, "pl", files, lengths));
            Assert.Contains("promo-pl.mp4", missing.Message, StringComparison.Ordinal);
            Assert.Contains(" pl ", missing.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// Why: a film made once per language shows, in a corner, a moment of another film in the same
    /// language; an inset file named with {lang} is the file of the language being cut, the same rule
    /// as a clip's, and a picture taken during the run is left as it was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_inset_named_with_lang_is_the_inset_of_the_language_being_cut()
    {
        var paths = Cueline.Artifacts.ProjectPaths.For(Path.GetTempPath(), new Cueline.Artifacts.ProjectConfig());
        var placed = new PlacedInset(3, 0, 1000, new InsetEntry("video", "{root}/clips/moment-{lang}.mp4", null, null, null));

        Assert.EndsWith(Path.Combine("clips", "moment-pl.mp4"), Cueline.Cli.Commands.Cut.InsetFile(placed, "run", paths, "pl"), StringComparison.Ordinal);
        Assert.EndsWith(Path.Combine("clips", "moment-en.mp4"), Cueline.Cli.Commands.Cut.InsetFile(placed, "run", paths, "en"), StringComparison.Ordinal);
    }

    private sealed class WithSound
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Clip("film.mp4", sound: true),
            Step.Clip("intro.mp4").Cue("en", "Two."),
        ];
    }

    private sealed class WithClip
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Cue("en", "One."),
            Step.OffCamera(() => Task.CompletedTask),
            Step.Clip("intro.mp4").Cue("en", "Two."),
            Step.Still().Cue("en", "Three."),
        ];
    }

    /// <summary>Step 1 for two seconds, the clip step's placeholder at 2000–2010, step 3 to 4000.</summary>
    private static FilmPlan Build(IReadOnlyDictionary<int, int>? clipMs = null, VoiceDocument? voice = null)
        => FilmPlan.Build(
            new TimelineDocument("1",
            [
                new TimelineTakeEntry(1, "take.webm", 10_000,
                [
                    new TimelineStepEntry(1, 0, 500, 2000),
                    new TimelineStepEntry(2, 2000, 2000, 2010),
                    new TimelineStepEntry(3, 2010, 2500, 4000),
                ],
                []),
            ]),
            new StepsDocument("1", "story", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "Story" },
            [
                new StepEntry(1, "still", Lines("One.")),
                new StepEntry(2, "clip", Lines("Two."), Clip: "intro.mp4"),
                new StepEntry(3, "still", Lines("Three.")),
            ]),
            voice,
            "en",
            400,
            clipMs: clipMs);

    private static Dictionary<string, LineEntry> Lines(string text) => new() { ["en"] = new LineEntry(null, [text]) };

    private static VoiceDocument Voice(int stepTwoMs)
        => new(
            "1",
            "story",
            new Dictionary<string, VoiceLanguage>
            {
                ["en"] = new VoiceLanguage("voice",
                [
                    new VoiceStepEntry(1, 1000, [new VoiceClip("1.wav", 1000)]),
                    new VoiceStepEntry(2, stepTwoMs, [new VoiceClip("2.wav", stepTwoMs)]),
                    new VoiceStepEntry(3, 1000, [new VoiceClip("3.wav", 1000)]),
                ]),
            },
            new Dictionary<string, int>());
}

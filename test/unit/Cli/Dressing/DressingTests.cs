using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// What comes before and after the recording — [opening video] [card] film [end slate] [closing video] —
/// and the variants that switch each of them on and off. Read as data and as the filter graph; the
/// real encode is in <see cref="DressingOnFilmTests"/>.
/// </summary>
public sealed class DressingTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    // --- timing ----------------------------------------------------------------------------------

    /// <summary>
    /// Why: the opening video and the card are both film before the first step, the end slate and the
    /// closing video both film after the last. The plan has to be given all of it, or every subtitle,
    /// chapter and still picture drifts by exactly the length of the video, and "What's new" — which
    /// reads the trail written into the film — keeps the slate or the video in its stretch.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Times_the_whole_film_against_the_dressing_at_both_ends()
    {
        var (leadIn, trail) = Cut.AroundMs(
            new DressingVideoOptions("intro.mp4", 1500, HasAudio: true),
            new BumperOptions("card.png", 2500),
            new BumperOptions("slate.png", 3000),
            new DressingVideoOptions("end.mp4", 2000, HasAudio: false));

        Assert.Equal((4000, 5000), (leadIn, trail));

        var plan = Plan(leadIn, trail);

        Assert.Equal(4000, plan.Clips[0].AtMs);
        Assert.Equal(6000, plan.Clips[1].AtMs);
        Assert.Equal(4000 + 4000 + 5000, plan.DurationMs);
        Assert.Equal(5000, plan.TrailMs);
        Assert.All(plan.Frames, f => Assert.InRange(f.AtMs, 4000, 8000));
    }

    /// <summary>
    /// Why: the subtitles, both kinds, and the chapters — in the film and as YouTube lines — are written
    /// from the plan; with an opening video they must start where the narrator does in the finished film,
    /// not where the recording does. And the clapperboard check must not look into the opening video,
    /// which is the project's own picture and may well be magenta.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Shifts_subtitles_chapters_and_the_slate_check_by_the_opening_video()
    {
        var plan = Plan(leadInMs: 1500 + 2500, trailMs: 3000 + 2000);

        Assert.Contains("00:00:04.000 --> ", Subtitles.ToText(plan), StringComparison.Ordinal);
        Assert.Contains("00:00:06.000 --> ", Subtitles.ToText(plan), StringComparison.Ordinal);
        Assert.Contains("00:00:04,000 --> ", Subtitles.ToSrt(plan), StringComparison.Ordinal);

        var chapters = Chapters.For(plan, Story(), "en");

        Assert.Equal([new FilmChapter("Intro", 0), new FilmChapter("Second", 6000)], chapters);
        Assert.Contains("00:06 Second", YouTubeChapters.Text(chapters, plan.DurationMs), StringComparison.Ordinal);
        Assert.All(SlateLeakCheck.Windows(plan), w => Assert.True(w.FromMs >= 4000, $"A window starts at {w.FromMs}, inside the opening."));
    }

    // --- the graph -------------------------------------------------------------------------------

    /// <summary>
    /// Why: the order is fixed and mirrored — opening video, card, film, end slate, closing video — and
    /// each video is opened after every other input, so that a film without them is handed to ffmpeg
    /// exactly as before. Each is brought to the film's size, rate and pixel shape, or concat refuses it.
    /// A video's sound is laid where it plays; a video without sound is never asked for any.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Joins_opening_video_card_film_slate_and_closing_video_in_that_order()
    {
        var graph = Graph(
            new DressingVideoOptions("intro.mp4", 1500, HasAudio: true),
            new DressingVideoOptions("end.mp4", 2000, HasAudio: false),
            card: true,
            slate: true,
            clips: 1,
            durationMs: 10_000);

        // One take, one narration clip, the card and the slate: the videos are inputs 4 and 5.
        Assert.Contains("[opening][card][shown][outro][closing]concat=n=5:v=1:a=0[video]", graph, StringComparison.Ordinal);
        Assert.Contains(
            "[4:v]setpts=PTS-STARTPTS,fps=30,tpad=stop_mode=clone:stop_duration=1.5,trim=duration=1.5,setpts=PTS-STARTPTS," +
            "scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2,setsar=1[opening]",
            graph,
            StringComparison.Ordinal);
        Assert.Contains("[5:v]setpts=PTS-STARTPTS,fps=30,tpad=stop_mode=clone:stop_duration=2,trim=duration=2", graph, StringComparison.Ordinal);
        Assert.Contains("[4:a]atrim=duration=1.5,asetpts=PTS-STARTPTS,aresample=48000,adelay=delays=0:all=1[openingsound]", graph, StringComparison.Ordinal);
        Assert.DoesNotContain("[5:a]", graph, StringComparison.Ordinal);
        Assert.Contains("[a0][openingsound]amix=inputs=2:duration=longest:normalize=0,apad[audio]", graph, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an end slate with a dissolve comes up over the film's last frame instead of cutting to it,
    /// and the film keeps its length: the film is held on that frame while the slate dissolves in, so
    /// the slate starts where the plan put it and the narration and chapters stay where they were.
    /// Without a dissolve the slate is joined exactly as before.
    /// </summary>
    [Fact]
    public void An_end_slate_with_a_dissolve_comes_up_over_the_last_frame_without_moving_anything()
    {
        static string Cut(int fadeMs) => new Cutter(new CutOptions
        {
            Width = 1920,
            Height = 1080,
            Bumper = new BumperOptions("card.png", 2000),
            Outro = new BumperOptions("slate.png", 3000, fadeMs),
        }).Filters(new FilmPlan([new FilmSegment(0, 0, 1000)], [], [], 12_000, TrailMs: 3000), new Dictionary<int, int> { [0] = 0 });

        var dissolved = Cut(800);

        // 12 s of film: 2 s of card, 7 s of recording, 3 s of slate — the dissolve inside the slate's 3 s.
        Assert.Contains("[shown]trim=duration=7,setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop_duration=0.8,", dissolved, StringComparison.Ordinal);
        Assert.Contains("[held][slate]xfade=transition=fade:duration=0.8:offset=7[ending]", dissolved, StringComparison.Ordinal);
        Assert.Contains("[card][ending]concat=n=2:v=1:a=0[video]", dissolved, StringComparison.Ordinal);

        var cut = Cut(0);

        Assert.DoesNotContain("xfade", cut, StringComparison.Ordinal);
        Assert.Contains("[card][shown][outro]concat=n=3:v=1:a=0[video]", cut, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the closing video plays at the very end, so its sound starts the length of the video before
    /// the film ends — and a film with no narration but a video with sound still has to have sound.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Lays_the_closing_videos_sound_at_the_end_even_with_nothing_said()
    {
        var graph = Graph(null, new DressingVideoOptions("end.mp4", 2000, HasAudio: true), durationMs: 10_000);

        Assert.Contains("[shown][closing]concat=n=2:v=1:a=0[video]", graph, StringComparison.Ordinal);
        Assert.Contains("[1:a]atrim=duration=2,asetpts=PTS-STARTPTS,aresample=48000,adelay=delays=8000:all=1[closingsound]", graph, StringComparison.Ordinal);
        Assert.Contains("[closingsound]amix=inputs=1:duration=longest:normalize=0,apad[audio]", graph, StringComparison.Ordinal);

        var silent = Graph(new DressingVideoOptions("intro.mp4", 1000, HasAudio: false), null, durationMs: 10_000);

        Assert.Contains("[opening][shown]concat=n=2:v=1:a=0[video]", silent, StringComparison.Ordinal);
        Assert.DoesNotContain("[audio]", silent, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: an inset is laid on the recording before anything is joined to it, so it is moved back by
    /// everything in front of the recording — the opening video as well as the card. Moved back by the
    /// card alone, it would show up the opening video's length too late.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Moves_an_inset_back_by_the_opening_video_and_the_card()
    {
        var options = new CutOptions
        {
            Bumper = new BumperOptions("card.png", 2500),
            OpeningVideo = new DressingVideoOptions("intro.mp4", 1000, HasAudio: false),
            Insets = [new InsetLayer(1, 4500, 3000, "inset.png", false, "top-right", 0.3)],
        };

        Assert.Equal(3500, options.LeadInMs);

        var graph = new Cutter(options).Filters(
            new FilmPlan([new FilmSegment(0, 0, 10_000)], [], [], 13_500), new Dictionary<int, int> { [0] = 0 });

        Assert.Contains("setpts=PTS-STARTPTS+1/TB", graph, StringComparison.Ordinal);
    }

    // --- switching each one off ------------------------------------------------------------------

    /// <summary>
    /// Why: a variant switches each of the four off on its own with null — the opening video, the card,
    /// the end slate, the closing video — and leaves the others. A card still written under its older
    /// name ("bumper", "outro") must go too when the variant says "opening.card": null, or the variant
    /// could never take it away; left out, the older name still gives the card, as it always has.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Null_switches_each_of_the_four_off_on_its_own()
    {
        Write("""
            {
              "look": {
                "bumper": { "seconds": 2 },
                "outro": { "seconds": 3 },
                "opening": { "video": "intro.mp4" },
                "closing": { "video": "end.mp4" }
              },
              "variants": {
                "no-opening-video": { "look": { "opening": { "video": null } } },
                "no-card": { "look": { "opening": { "card": null } } },
                "no-slate": { "look": { "closing": { "card": null } } },
                "no-closing-video": { "look": { "closing": { "video": null } } },
                "bare": { "look": { "opening": null, "closing": null } }
              }
            }
            """);

        var film = Look(null);
        Assert.Equal(("intro.mp4", 2.0, 3.0, "end.mp4"), (film.Opening!.Video, film.OpeningCard!.Seconds, film.ClosingCard!.Seconds, film.Closing!.Video));

        var noOpeningVideo = Look("no-opening-video");
        Assert.Null(noOpeningVideo.Opening!.Video);
        Assert.Equal((2.0, 3.0, "end.mp4"), (noOpeningVideo.OpeningCard!.Seconds, noOpeningVideo.ClosingCard!.Seconds, noOpeningVideo.Closing!.Video));

        var noCard = Look("no-card");
        Assert.Null(noCard.OpeningCard);
        Assert.Equal(("intro.mp4", 3.0, "end.mp4"), (noCard.Opening!.Video, noCard.ClosingCard!.Seconds, noCard.Closing!.Video));

        var noSlate = Look("no-slate");
        Assert.Null(noSlate.ClosingCard);
        Assert.Equal(("intro.mp4", 2.0, "end.mp4"), (noSlate.Opening!.Video, noSlate.OpeningCard!.Seconds, noSlate.Closing!.Video));

        var noClosingVideo = Look("no-closing-video");
        Assert.Null(noClosingVideo.Closing!.Video);
        Assert.Equal(("intro.mp4", 2.0, 3.0), (noClosingVideo.Opening!.Video, noClosingVideo.OpeningCard!.Seconds, noClosingVideo.ClosingCard!.Seconds));

        var bare = Look("bare");
        Assert.Equal((null, null, null, null), (bare.Opening?.Video, bare.OpeningCard, bare.ClosingCard, bare.Closing?.Video));
    }

    /// <summary>
    /// Why: a project that writes none of the new keys must render exactly as before — the card is
    /// "bumper", the slate "outro" — and one that writes the new ones gets them over the older names.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_older_names_give_the_cards_until_the_new_ones_are_written()
    {
        var old = new LookEntry { Bumper = new BumperEntry { Seconds = 2 }, Outro = new OutroEntry { Seconds = 3 } };

        Assert.Equal((2.0, 3.0), (old.OpeningCard!.Seconds, old.ClosingCard!.Seconds));
        Assert.Equal((null, null), (new LookEntry().OpeningCard, new LookEntry().ClosingCard));

        var both = old with
        {
            Opening = new OpeningEntry { Card = new BumperEntry { Seconds = 4 } },
            Closing = new ClosingEntry { Video = "end.mp4" },
        };

        Assert.Equal((4.0, 3.0), (both.OpeningCard!.Seconds, both.ClosingCard!.Seconds));
    }

    // --- variants --------------------------------------------------------------------------------

    /// <summary>
    /// Why: a variant's film goes beside the film it was cut from, named after it and the variant, so
    /// neither overwrites the other — and a name that cannot be part of a file name stops the cut
    /// before anything is encoded.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Names_a_variants_film_after_the_film_and_the_variant()
    {
        Assert.Equal("a-story-en-short", Cut.VariantName("a-story-en", "short"));
        Assert.Equal("a-story-en", Cut.VariantName("a-story-en", null));

        Cut.CheckVariantName("short");
        Cut.CheckVariantName(null);

        foreach (var bad in new[] { "two words", "a/b", "a\\b", " short", "" })
            Assert.Throws<RenderException>(() => Cut.CheckVariantName(bad));
    }

    /// <summary>
    /// Why: cutting a variant again takes away what its earlier cut left — and nothing else: the film
    /// itself, its guide and every other variant stay beside it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Clears_only_the_variants_own_files()
    {
        Directory.CreateDirectory(root);

        string[] kept = ["a-en.mp4", "a-en.vtt", "guide.md", "a-en-long.mp4", "a-en-short-cut.mp4"];
        string[] cleared = ["a-en-short.mp4", "a-en-short.vtt", "a-en-short.srt", "a-en-short.chapters.txt", "a-en-short.poster.png", "a-en-short.vertical.mp4"];

        foreach (var file in kept.Concat(cleared))
            File.WriteAllText(Path.Combine(root, file), "x");

        Cut.ClearVariant(root, "a-en-short");

        Assert.All(kept, f => Assert.True(File.Exists(Path.Combine(root, f)), f));
        Assert.All(cleared, f => Assert.False(File.Exists(Path.Combine(root, f)), f));
    }

    /// <summary>
    /// Why: <c>render --variant</c> cuts from the recording there is and records only when there is none.
    /// A recording is the story's steps and, per language, a timeline whose every take is on disk; a
    /// timeline whose video went missing is no recording.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Knows_whether_there_is_a_recording_to_cut_a_variant_from()
    {
        Write("{}");

        var config = ProjectConfig.Load(root);
        var workspace = new Workspace(root, config, ProjectPaths.For(root, config), null, null);
        var folder = workspace.ArtifactsFor("s");

        Assert.False(Cut.HasRecording(workspace, "s", null));

        Json.Write(
            new StepsDocument(Json.FormatVersion, "s", 0, 0, false, ["en"], new Dictionary<string, string>(), []),
            folder,
            StepsFile.FileName);

        Assert.False(Cut.HasRecording(workspace, "s", null));

        Json.Write(
            new TimelineDocument(Json.FormatVersion, [new TimelineTakeEntry(0, "take.webm", 0, [], [])]),
            folder,
            TimelineFile.FileName);

        Assert.False(Cut.HasRecording(workspace, "s", Language.Parse("en")));

        Directory.CreateDirectory(Path.Combine(folder, "record"));
        File.WriteAllText(Path.Combine(folder, "record", "take.webm"), "x");

        Assert.True(Cut.HasRecording(workspace, "s", null));
    }

    /// <summary>
    /// Why: a variant is cut from the recording there is, so one that changes something read while
    /// recording must stop <c>cueline render --variant</c> at once — before anything is said, recorded
    /// or cut — naming the key.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Render_refuses_a_variant_that_changes_what_is_recorded_before_anything_runs()
    {
        Write("""
            {
              "test": { "command": "a-command-that-must-never-run" },
              "variants": { "recorded": { "look": { "highlight": "outline" } } }
            }
            """);

        var refused = await Assert.ThrowsAsync<ProjectConfigException>(() => Cueline.Cli.Commands.Render.RunContractAsync(
            root, "s", null, silent: true, measure: false, framesOnly: false, exports: [], variant: "recorded"));

        Assert.Contains("\"look.highlight\" in variant \"recorded\"", refused.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(root, ".cueline", "cache", "work", "s")));
    }

    // --- material --------------------------------------------------------------------------------

    private LookEntry Look(string? variant)
        => ProjectConfig.LoadFor(root, new ConfigScope(Variant: variant)).Look;

    private void Write(string json)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), json);
    }

    private static string Graph(
        DressingVideoOptions? opening, DressingVideoOptions? closing, bool card = false, bool slate = false, int clips = 0, int durationMs = 10_000)
    {
        var cutter = new Cutter(new CutOptions
        {
            Width = 1920,
            Height = 1080,
            Bumper = card ? new BumperOptions("card.png", 2500) : null,
            Outro = slate ? new BumperOptions("slate.png", 3000) : null,
            OpeningVideo = opening,
            ClosingVideo = closing,
        });

        var placed = Enumerable.Range(0, clips)
            .Select(i => new PlacedClip(i + 1, $"voice/en/{i}.wav", 4000 + (i * 500), 400, "said"))
            .ToList();

        return cutter.Filters(new FilmPlan([new FilmSegment(0, 0, 1000)], placed, [], durationMs), new Dictionary<int, int> { [0] = 0 });
    }

    /// <summary>Two steps of two seconds, each saying one sentence of a second, cut with what is around them.</summary>
    private static FilmPlan Plan(int leadInMs, int trailMs)
        => FilmPlan.Build(
            new TimelineDocument(
                Json.FormatVersion,
                [new TimelineTakeEntry(0, "take-0.webm", 0, [new TimelineStepEntry(1, 0, 2000, 2000), new TimelineStepEntry(2, 2000, 4000, 4000)], [])]),
            Story(),
            new VoiceDocument(
                Json.FormatVersion,
                "a-story",
                new Dictionary<string, VoiceLanguage>
                {
                    ["en"] = new("a-voice", [new VoiceStepEntry(1, 1000, [new VoiceClip("voice/en/1-0.wav", 1000)]), new VoiceStepEntry(2, 1000, [new VoiceClip("voice/en/2-0.wav", 1000)])]),
                },
                new Dictionary<string, int>()),
            "en",
            paragraphPauseMs: 400,
            leadInMs: leadInMs,
            trailMs: trailMs);

    private static StepsDocument Story() => new(
        Json.FormatVersion,
        "a-story",
        0,
        0,
        false,
        ["en"],
        new Dictionary<string, string> { ["en"] = "A story" },
        [
            new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new("Intro", ["Welcome."]) }),
            new StepEntry(2, "action", new Dictionary<string, LineEntry> { ["en"] = new("Second", ["The second step."]) }),
        ]);
}

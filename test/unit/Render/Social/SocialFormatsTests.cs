using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The vertical and square versions as arithmetic: which formats a project asked for, the camera's
/// window and its path, which stretches are fitted whole, and the subtitles — all without ffmpeg.
/// </summary>
public sealed class SocialFormatsTests
{
    /// <summary>
    /// Why: a misspelt format ("portrait") made silently into nothing is a campaign without its videos,
    /// found out after the render. It must stop the run with the name in the message; repeated and
    /// differently cased names are one request, made once.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_formats_asked_for_and_refuses_one_that_is_not()
    {
        Assert.Equal([SocialFormat.Vertical, SocialFormat.Square], SocialFormat.Parse(["Square", "vertical", "square"], "test"));
        Assert.Empty(SocialFormat.ParseOption("none"));
        Assert.Equal([SocialFormat.Vertical], SocialFormat.ParseOption("vertical"));

        var refused = Assert.Throws<RenderException>(() => SocialFormat.ParseOption("vertical,portrait"));
        Assert.Contains("\"portrait\"", refused.Message, StringComparison.Ordinal);
        Assert.Contains("--formats", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the formats are off unless asked for (each is one more encode of every film), and the
    /// command line's --formats wins over cueline.json for that one run — "none" included.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Makes_no_version_unless_asked_and_lets_the_command_line_decide()
    {
        var plain = new ProjectConfig();
        var asking = new ProjectConfig { Encoding = new EncodingEntry { Formats = ["square"] } };

        Assert.Empty(Cut.FormatsFor(plain, option: null));
        Assert.Equal([SocialFormat.Square], Cut.FormatsFor(asking, option: null));
        Assert.Equal([SocialFormat.Vertical], Cut.FormatsFor(asking, "vertical"));
        Assert.Empty(Cut.FormatsFor(asking, "none"));
        Assert.Throws<RenderException>(() => Cut.FormatsFor(new ProjectConfig { Encoding = new EncodingEntry { Formats = ["tall"] } }, null));
    }

    /// <summary>
    /// Why: the names and sizes are what the platforms take — 1080×1920 for Reels, Shorts and TikTok,
    /// 1080×1080 for LinkedIn — and the files sit beside the film as &lt;slug&gt;-&lt;lang&gt;.vertical.mp4.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_each_version_at_its_platform_size_beside_the_film()
    {
        Assert.Equal((1080, 1920), (SocialFormat.Vertical.Width, SocialFormat.Vertical.Height));
        Assert.Equal((1080, 1080), (SocialFormat.Square.Width, SocialFormat.Square.Height));
        Assert.Equal("signing-in-en.vertical.mp4", SocialFormat.Vertical.FileFor("signing-in-en"));
        Assert.Equal("signing-in-en.square.mp4", SocialFormat.Square.FileFor("signing-in-en"));
    }

    /// <summary>
    /// Why: the window is the largest of the version's shape the film holds — the whole height of a
    /// landscape film — with even sides, or the encoder refuses it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Looks_through_the_largest_window_of_the_versions_shape()
    {
        Assert.Equal((608, 1080), SocialCamera.Window(1920, 1080, SocialFormat.Vertical));
        Assert.Equal((1080, 1080), SocialCamera.Window(1920, 1080, SocialFormat.Square));
        Assert.Equal((450, 800), SocialCamera.Window(1280, 800, SocialFormat.Vertical));
    }

    /// <summary>
    /// Why: the camera follows what the steps touched, so the plan has to say where that was in the
    /// finished film — after the title card and the cuts — and in the picture as shown, which inside a
    /// close-up is the close-up and not the whole screen.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_plan_says_where_each_step_looked_in_the_finished_film()
    {
        var plan = Plan(
            [(1, 0, 2000, (960, 540, 96, 54)), (2, 2000, 4000, null), (3, 64000, 66000, (0, 0, 192, 108))],
            cuts: [(4000, 64000)],
            leadInMs: 1500);

        Assert.Equal([1, 3], plan.Targets.Select(t => t.N));

        var first = plan.Targets[0];
        Assert.Equal(1500, first.AtMs);
        Assert.Equal(1500 + 1500, first.ActionMs);
        Assert.Equal(new ControlBox(0.5, 0.5, 0.05, 0.05), first.Boxes.Single());
        Assert.Equal(1920 / 1080.0, first.Aspect, 6);

        // After the minute of off-camera work is taken out, step 3 begins where step 2 ended.
        Assert.Equal(1500 + 4000, plan.Targets[1].AtMs);
    }

    /// <summary>
    /// Why: plan.json is frozen in the conformance cases, byte for byte, and the camera's targets are
    /// only a reading of the timeline's marks. A version only some projects ask for must not change the
    /// plan every implementation is held to.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_targets_are_not_written_into_plan_json()
    {
        var plan = Plan([(1, 0, 2000, (960, 540, 96, 54))]);

        Assert.NotEmpty(plan.Targets);
        Assert.DoesNotContain("targets", Json.ToText(plan), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Why: a camera that sets off when the step begins shows the click from behind. It must set off
    /// LeadMs before the step, not move earlier than that, and have the target well in its window by
    /// the time the step's action is under way.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Sets_off_before_the_step_so_the_target_is_in_frame_in_time()
    {
        var scene = Scene([new CameraAim(0, Box(200, 500)), new CameraAim(3000 - SocialCamera.LeadMs, Box(1600, 500))]);
        var path = Positions(scene);

        // Still on the first target until it sets off.
        Assert.Equal(path[0], path[Frame(3000 - SocialCamera.LeadMs) - 1]);
        Assert.NotEqual(path[0], path[Frame(3000 - SocialCamera.LeadMs) + 3]);

        // The target (1600..1640) inside the window, clear of its edges, 300 ms into the step.
        var left = path[Frame(3300)];
        Assert.True(left + (608 * SocialCamera.DeadZoneShare) <= 1600 && 1640 <= left + 608, $"The window starts at {left}.");
    }

    /// <summary>
    /// Why: without a dead zone every step to a neighbouring field is a twitch. A target already
    /// comfortably inside the window must not move the camera at all.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Does_not_move_for_a_target_already_comfortably_in_view()
    {
        var scene = Scene([new CameraAim(0, Box(960, 500)), new CameraAim(2000, Box(1000, 520)), new CameraAim(4000, Box(880, 480))]);

        Assert.Single(SocialCamera.Path(scene));
    }

    /// <summary>
    /// Why: a spring that is not critically damped wobbles past its target and back, which on a phone
    /// reads as seasickness. The window must approach a new target from one side only and stop on it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Glides_to_a_new_target_without_overshooting()
    {
        var scene = Scene([new CameraAim(0, Box(200, 500)), new CameraAim(1000, Box(1300, 500))]);
        var path = Positions(scene);
        var final = path[^1];

        for (var frame = 1; frame < path.Count; frame++)
        {
            Assert.True(path[frame] >= path[frame - 1], $"Frame {frame} moves back: {path[frame - 1]} → {path[frame]}.");
            Assert.True(path[frame] <= final, $"Frame {frame} passes the target: {path[frame]} > {final}.");
        }

        // Settled on the target's centre, 1320 - 304.
        Assert.Equal(1016, final);
        Assert.Equal(final, path[Frame(1000 + (3 * SocialCamera.SettleMs))]);
    }

    /// <summary>
    /// Why: at a cut the picture changes anyway, and a camera gliding across it looks late. At a cut
    /// the window jumps straight to the new target — and an aim set off just before a cut waits for it,
    /// instead of panning across the scene that is ending.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Jumps_at_a_cut_instead_of_gliding_across_it()
    {
        var scene = Scene([new CameraAim(0, Box(200, 500)), new CameraAim(2700, Box(1500, 500))], snaps: [0, 3000]);
        var path = Positions(scene);

        Assert.Equal(path[0], path[Frame(3000) - 1]);
        Assert.Equal(1520 - 304, path[Frame(3000)]);
    }

    /// <summary>
    /// Why: the window can never leave the film — a target at its very edge is shown with the window
    /// against that edge, not centred on it with black beyond.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_the_window_inside_the_film()
    {
        Assert.Equal(1920 - 608, Positions(Scene([new CameraAim(0, Box(1900, 500))]))[0]);
        Assert.Equal(0, Positions(Scene([new CameraAim(0, Box(0, 500))]))[0]);
    }

    /// <summary>
    /// Why: a step that touched two things too far apart to frame together is followed from one to the
    /// other — the first before the step begins, the next while it acts — rather than framed on the
    /// empty middle between them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Follows_two_things_too_far_apart_to_frame_together_in_turn()
    {
        var target = new CameraTarget(4, 2000, 4000, [new ControlBox(0.05, 0.5, 0.02, 0.02), new ControlBox(0.9, 0.5, 0.02, 0.02)], 1920 / 1080.0);

        var aims = SocialCamera.Aims([target], 1920, 1080, (608, 1080));

        Assert.Equal([2000 - SocialCamera.LeadMs, 3000 - SocialCamera.LeadMs], aims.Select(a => a.AtMs));
        Assert.Equal(96, aims[0].Box.X, 3);
        Assert.Equal(1728, aims[1].Box.X, 3);

        var near = new CameraTarget(5, 2000, 4000, [new ControlBox(0.4, 0.5, 0.02, 0.02), new ControlBox(0.5, 0.5, 0.02, 0.02)], 1920 / 1080.0);
        Assert.Single(SocialCamera.Aims([near], 1920, 1080, (608, 1080)));
    }

    /// <summary>
    /// Why: a title card, an end slate and a clip are pages designed for a landscape screen; cut to a
    /// third of their width they lose their words. They are fitted whole, and two fitted stretches that
    /// nearly meet are joined so the camera does not cut in for a moment between them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Fits_the_card_the_clips_and_the_end_slate_whole()
    {
        var plan = new FilmPlan(
            [
                new FilmSegment(1, 0, 3000),
                new FilmSegment(1, 0, 2000, Clip: "intro.mp4", ClipStep: 2),
                new FilmSegment(1, 3000, 3500),
                new FilmSegment(1, 0, 1000, Clip: "agenda.mp4", ClipStep: 4),
                new FilmSegment(1, 3500, 8000),
            ],
            [],
            [],
            1000 + 3000 + 2000 + 500 + 1000 + 4500 + 2000,
            TrailMs: 2000);

        var cut = new SocialCut(new CutOptions { Bumper = new BumperOptions("card.png", 1000) });

        // The card; the two clips, with the half second of recording between them fitted too; the end slate.
        Assert.Equal([(0, 1000), (4000, 7500), (12000, 14000)], cut.Fitted(plan, (608, 1080)));
    }

    /// <summary>
    /// Why: an inset is what the narrator is talking about while it shows. One that fits in the window
    /// turns the camera towards it, and the camera goes back to the step's target once it has gone; one
    /// too wide for the window is fitted whole with the film round it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Turns_to_an_inset_that_fits_and_fits_one_that_does_not_whole()
    {
        var plan = new FilmPlan([new FilmSegment(1, 0, 10000)], [], [], 10000)
        {
            Targets = [new CameraTarget(1, 0, 500, [new ControlBox(0.1, 0.5, 0.02, 0.02)], 1920 / 1080.0)],
        };

        var narrow = new InsetLayer(1, 2000, 3000, "inset.png", false, "top-right", 0.3);
        var wide = new InsetLayer(2, 6000, 2000, "wide.png", false, "top-left", 0.6);
        var cut = new SocialCut(new CutOptions { Insets = [narrow, wide] });

        Assert.Equal([(6000, 8000 + 250)], cut.Fitted(plan, (608, 1080)));

        var scene = cut.Scene(plan, (608, 1080));
        var path = SocialCamera.Path(scene);
        var at = (int ms) => path.Last(p => p.Frame <= Frame(ms)).X;

        // Centred on the inset at the right (1312..1888) while it shows; back on the step's target at
        // the left once it has gone — exactly there by the end of the wide inset, which was fitted whole.
        Assert.Equal(1600 - 304, at(4000));
        Assert.True(at(5900) < 200, $"The window is at {at(5900)}, not back at the step's target.");
        Assert.Equal(0, at(8300));
    }

    /// <summary>
    /// Why: the window is moved by commands ffmpeg reads as the film plays, one short line per frame
    /// it moves — never one expression holding the whole path, which outgrows ffmpeg's parser in a film
    /// of a few minutes. Each is due by the frame it belongs to, not one later.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Moves_the_window_by_commands_due_on_their_frame()
    {
        var cut = new SocialCut(new CutOptions { Width = 1920, Height = 1080, Fps = 30 });

        var commands = cut.Commands([new CameraPosition(0, 100, 0), new CameraPosition(1, 104, 0), new CameraPosition(31, 120, 0)], (608, 1080));

        Assert.Equal("0.033 crop@camera x 104;\n1.033 crop@camera x 120;\n", commands);
    }

    /// <summary>
    /// Why: LinkedIn takes SubRip and refuses WebVTT, and a feed's player shows a whole paragraph as a
    /// wall over half the picture. The .srt has the same words, cut into numbered pieces of at most two
    /// lines of 42, broken after a sentence where one ends, with comma milliseconds, and its times inside
    /// the paragraph's own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_subrip_in_pieces_short_enough_to_read_on_a_phone()
    {
        var plan = new FilmPlan(
            [new FilmSegment(1, 0, 20000)],
            [
                new PlacedClip(1, "a.wav", 1000, 6000, "Open the settings of your account first. Then choose the language you want the whole application to speak, and save it."),
                new PlacedClip(2, "b.wav", 9000, 1500, "Done."),
            ],
            [],
            20000);

        var srt = Subtitles.ToSrt(plan);
        var blocks = srt.Split("\n\n");

        Assert.StartsWith("1\n00:00:01,000 --> ", srt, StringComparison.Ordinal);
        Assert.Equal("Open the settings of your account first.", blocks[0].Split('\n')[2]);
        Assert.Equal("Then choose the language you want the\nwhole application to speak, and save it.", string.Join('\n', blocks[1].Split('\n')[2..]));
        Assert.EndsWith("00:00:10,500\nDone.\n", srt, StringComparison.Ordinal);

        foreach (var block in blocks)
        {
            var lines = block.Trim('\n').Split('\n');

            Assert.InRange(lines.Length - 2, 1, 2);
            Assert.All(lines.Skip(2), line => Assert.True(line.Length <= Subtitles.SrtLineChars, $"\"{line}\" is too long."));
        }

        var pieces = Subtitles.Pieces(plan, Subtitles.SrtLineChars).Where(p => p.AtMs < 9000).ToList();
        Assert.Equal(1000, pieces[0].AtMs);
        Assert.Equal(7000, pieces[^1].EndMs);
        Assert.Equal(
            "Open the settings of your account first. Then choose the language you want the whole application to speak, and save it.",
            string.Join(' ', pieces.Select(p => p.Text)));
    }

    /// <summary>
    /// Why: the burned subtitles are for a phone with the sound off: large, on a box, above what the
    /// platform lays over the bottom of a vertical video — in the version's own pixels — and a brace or
    /// backslash in a sentence is shown as written, not read as an ASS instruction.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Burns_large_boxed_subtitles_above_the_platforms_controls()
    {
        var plan = new FilmPlan([new FilmSegment(1, 0, 5000)], [new PlacedClip(1, "a.wav", 500, 2000, "Type {name} in C:\\data.")], [], 5000);

        var script = BurnedSubtitles.Script(plan, SocialFormat.Vertical);

        Assert.Contains("PlayResX: 1080\nPlayResY: 1920\n", script, StringComparison.Ordinal);
        Assert.Contains("Style: Default,Arial,64,", script, StringComparison.Ordinal);

        // BorderStyle 3 (a box), bottom centre, 422 px up: above the caption and buttons of Reels and TikTok.
        Assert.Contains(",3,12,0,2,76,76,422,1\n", script, StringComparison.Ordinal);
        Assert.Contains("Dialogue: 0,0:00:00.50,0:00:02.50,Default,,0,0,0,,Type (name) in C:/data.\n", script, StringComparison.Ordinal);

        // A piece longer than a line is broken into two balanced lines before libass sees it.
        var longer = new FilmPlan([new FilmSegment(1, 0, 5000)], [new PlacedClip(1, "a.wav", 0, 2000, "Choose the language and save it")], [], 5000);
        Assert.Contains(",,Choose the language\\Nand save it\n", BurnedSubtitles.Script(longer, SocialFormat.Vertical), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a few words cut off from a sentence that ran too long would flash up alone for a tenth of a
    /// second; they share the last piece's words instead. A short sentence of its own stays its own
    /// piece. And no line of a SubRip piece is longer than 42 when a break can keep both within it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_no_scrap_of_a_sentence_on_its_own()
    {
        var running = "Then choose the language you want the whole application to speak and keep going until it is.";
        var pieces = Subtitles.Pieces(new FilmPlan([new FilmSegment(1, 0, 9000)], [new PlacedClip(1, "a.wav", 0, 9000, running)], [], 9000), 42);

        Assert.Equal(2, pieces.Count);
        Assert.All(pieces, p => Assert.True(p.Text.Length >= 25, $"\"{p.Text}\" is a scrap."));
        Assert.Equal(running, string.Join(' ', pieces.Select(p => p.Text)));

        var separate = Subtitles.Pieces(
            new FilmPlan([new FilmSegment(1, 0, 9000)], [new PlacedClip(1, "a.wav", 0, 9000, "Open the settings of your account first. Done.")], [], 9000), 42);
        Assert.Equal(["Open the settings of your account first.", "Done."], separate.Select(p => p.Text));

        Assert.Equal(
            "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\nbb cc dd",
            Subtitles.TwoLines("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa bb cc dd", 42));
    }

    /// <summary>
    /// Why: with several insets, the camera has to come back from each to the step under way — the
    /// latest step that looked somewhere — and never to where an earlier inset sent it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Comes_back_from_each_inset_to_the_step_under_way()
    {
        var aspect = 1920 / 1080.0;
        var plan = new FilmPlan([new FilmSegment(1, 0, 14000)], [], [], 14000)
        {
            Targets =
            [
                new CameraTarget(1, 0, 500, [new ControlBox(0.05, 0.5, 0.02, 0.02)], aspect),
                new CameraTarget(2, 6000, 6500, [new ControlBox(0.5, 0.5, 0.02, 0.02)], aspect),
            ],
        };

        var cut = new SocialCut(new CutOptions
        {
            Insets =
            [
                new InsetLayer(1, 2000, 2000, "one.png", false, "top-right", 0.3),
                new InsetLayer(3, 8000, 2000, "two.png", false, "top-left", 0.3),
            ],
        });

        var path = SocialCamera.Path(cut.Scene(plan, (608, 1080)));
        var at = (int ms) => path.Last(p => p.Frame <= Frame(ms)).X;

        // After the second inset, back on step 2 in the middle (centre 979, so 674), not on step 1 at the left.
        Assert.Equal(674, at(13500));
    }

    /// <summary>
    /// Why: a step whose start was cut out (waiting removed) still acts on camera, and the camera has to
    /// follow it from the moment its action is in the film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Follows_a_step_whose_start_was_cut()
    {
        var plan = Plan([(1, 0, 2000, null), (2, 2000, 6000, (960, 540, 96, 54))], cuts: [(1500, 3000)]);

        Assert.Equal(1500, plan.Targets.Single().AtMs);
    }

    private static CameraScene Scene(IReadOnlyList<CameraAim> aims, IReadOnlyList<int>? snaps = null)
        => new(1920, 1080, 608, 1080, 30, 6000, aims, snaps ?? [0]);

    /// <summary>The window's left edge on every frame.</summary>
    private static List<int> Positions(CameraScene scene)
    {
        var path = SocialCamera.Path(scene);
        var frames = (int)Math.Ceiling(scene.DurationMs * scene.Fps / 1000.0);

        return [.. Enumerable.Range(0, frames).Select(f => path.Last(p => p.Frame <= f).X)];
    }

    private static int Frame(int ms) => (int)Math.Ceiling(ms * 30 / 1000.0);

    private static Rect Box(int x, int y) => new(x, y, 40, 40);

    private static FilmPlan Plan(
        (int N, int From, int To, (int X, int Y, int W, int H)? Mark)[] steps,
        (int From, int To)[]? cuts = null,
        int leadInMs = 0)
    {
        var take = new TimelineTakeEntry(
            0,
            "take-0.webm",
            0,
            [.. steps.Select(s => new TimelineStepEntry(
                s.N, s.From, s.To - 500, s.To, s.Mark is { } m ? [new TimelineMarkEntry(m.X, m.Y, m.W, m.H)] : null))],
            [.. (cuts ?? []).Select(c => new TimelineCutEntry(c.From, c.To))]);

        var story = new StepsDocument(
            Json.FormatVersion, "a-story", 0, 0, false, ["en"], new Dictionary<string, string>(),
            [.. steps.Select(s => new StepEntry(s.N, "action", null, null))]);

        return FilmPlan.Build(
            new TimelineDocument(Json.FormatVersion, [take]), story, voice: null, "en", paragraphPauseMs: 400,
            leadInMs: leadInMs, pictureWidth: 1920, pictureHeight: 1080);
    }
}

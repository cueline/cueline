using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Insets — the small picture a step shows in a corner of the film — from the story that asks for
/// one to the filter graph that lays it on.
/// </summary>
public sealed class InsetTests : IDisposable
{
    private readonly TempFolder folder = new();

    public InsetTests() => Directory.CreateDirectory(folder);

    public void Dispose() => folder.Dispose();

    // --- the story ---------------------------------------------------------------------------------

    /// <summary>
    /// Why: a frame mechanism is wanted "with a setting where it is" — a step names what it
    /// shows, and optionally where and how large; what it leaves out comes from the project.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_step_keeps_what_its_inset_shows_where_and_how_large()
    {
        var step = Step.Still().Inset("{assets}/look-dim.png", InsetPosition.Left, size: 0.4, caption: " look.highlight: dim ");

        Assert.NotNull(step.InsetFrame);
        Assert.Equal(InsetSourceKind.Image, step.InsetFrame.Source.Kind);
        Assert.Equal("{assets}/look-dim.png", step.InsetFrame.Source.File);
        Assert.Equal(InsetPosition.Left, step.InsetFrame.Position);
        Assert.Equal(0.4, step.InsetFrame.Size);
        Assert.Equal("look.highlight: dim", step.InsetFrame.Caption);
    }

    /// <summary>
    /// Why: a plain string is the shortest way to name an inset, and a video named that way must loop
    /// as a video, not be read as one frame of a picture.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("intro.webm", InsetSourceKind.Video)]
    [InlineData("loop.GIF", InsetSourceKind.Video)]
    [InlineData("demo.mp4", InsetSourceKind.Video)]
    [InlineData("board.png", InsetSourceKind.Image)]
    [InlineData("slide.jpg", InsetSourceKind.Image)]
    public void A_file_named_by_a_string_is_read_as_a_video_or_a_picture_by_its_extension(string file, InsetSourceKind kind)
        => Assert.Equal(kind, Step.Still().Inset(file).InsetFrame!.Source.Kind);

    /// <summary>
    /// Why: an off-camera step is cut out of the film, so an inset on it would be paid for and never
    /// seen; and a second inset on one step is a mistake, not more content.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_an_inset_nobody_would_see_and_a_second_one_on_the_same_step()
    {
        Assert.Throws<InvalidOperationException>(() => Step.OffCamera(() => Task.CompletedTask).Inset("a.png"));
        Assert.Throws<InvalidOperationException>(() => Step.Still().Inset("a.png").Inset("b.png"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Step.Still().Inset("a.png", size: 0.01));
        Assert.Throws<ArgumentOutOfRangeException>(() => Step.Still().Inset("a.png", size: 1.5));
        Assert.Throws<ArgumentException>(() => Step.Still().Inset(" "));
    }

    /// <summary>
    /// Why: the story is read once with no browser, before speech is paid for. A capture is a lambda
    /// like a step's action, and must not be called while the story is read.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_capture_is_not_taken_while_the_story_is_read()
    {
        var taken = false;
        var step = Step.Still().Inset(InsetSource.Capture(() =>
        {
            taken = true;
            return Task.FromResult(Picture());
        }));

        Assert.Equal(InsetSourceKind.Capture, step.InsetFrame!.Source.Kind);
        Assert.False(taken);
    }

    /// <summary>
    /// Why: steps.json is what the renderer cuts from. An inset has to travel there with exactly what
    /// the story said — and nothing where it said nothing, so look.inset still decides at the cut.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_the_inset_and_the_clip_into_steps_json_and_nothing_for_a_step_without_them()
    {
        var json = StepsFile.ToJson(StoryReader.Read(typeof(Showcase)));

        Assert.Contains("\"inset\": {\n        \"source\": \"image\",\n        \"file\": \"{assets}/board.png\",\n        \"position\": \"bottom-left\",\n        \"size\": 0.25,\n        \"caption\": \"look.inset\"\n      }", json.ReplaceLineEndings("\n"));
        Assert.Contains("\"kind\": \"clip\"", json);
        Assert.Contains("\"clip\": \"intro.html\"", json);
        Assert.Contains("\"clipSeconds\": 4", json);
        Assert.Contains("\"source\": \"capture\"", json);
        Assert.Equal(3, json.Split("\"n\":").Length - 1);
        Assert.Equal(2, json.Split("\"inset\"").Length - 1);
    }

    // --- the run -----------------------------------------------------------------------------------

    /// <summary>
    /// Why: a plain test run has nobody to show an inset to and must not spend time photographing;
    /// a filmed run must take the picture and hand it to the timeline.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Takes_the_picture_on_a_filmed_run_and_not_on_a_plain_one()
    {
        var calls = 0;
        Step[] story =
        [
            Step.Do(() => Task.CompletedTask).Inset(InsetSource.Capture(() =>
            {
                calls++;
                return Task.FromResult(Picture());
            })),
        ];

        var plain = await new PagelessStage().PlayAsync(story, new PlayOptions());
        var filmed = await new PagelessStage().PlayAsync(story, new PlayOptions { CaptureInsets = true });

        Assert.Equal(1, calls);
        Assert.Null(plain.Steps[0].Inset);
        Assert.NotNull(filmed.Steps[0].Inset);
    }

    /// <summary>
    /// Why: a picture taken during the run lives beside the timeline that names it, with the box to
    /// draw on it — the renderer runs in another process and has nothing else to go on.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_a_picture_taken_during_the_run_beside_the_timeline()
    {
        var picture = Picture() with { Highlight = new PixelRect(4, 5, 6, 7) };
        var timeline = new Timeline([new TimelineStep(3, TimeSpan.Zero, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200), [], picture)], []);

        TimelineFile.Write(timeline, [new Take(1, null, TimeSpan.Zero, TimeSpan.FromMilliseconds(300))], folder);

        var written = Json.Read<TimelineDocument>(Path.Combine(folder, TimelineFile.FileName));
        var inset = written.Takes[0].Steps[0].Inset!;

        Assert.Equal("insets/step-03.png", inset.File);
        Assert.Equal((2, 1), (inset.Width, inset.Height));
        Assert.Equal(new TimelineMarkEntry(4, 5, 6, 7), inset.Highlight);
        Assert.Equal(picture.Png, File.ReadAllBytes(Path.Combine(folder, "insets", "step-03.png")));
    }

    /// <summary>
    /// Why: InsetPicture.FromPng reads the size from the PNG itself so a capture function only hands
    /// over bytes; a wrong size would put the highlight box in the wrong place.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_a_picture_s_size_from_the_png_itself()
    {
        var picture = InsetPicture.FromPng(Png(640, 360));

        Assert.Equal((640, 360), (picture.Width, picture.Height));
        Assert.Throws<ArgumentException>(() => InsetPicture.FromPng([1, 2, 3]));
    }

    // --- the plan ----------------------------------------------------------------------------------

    /// <summary>
    /// Why: the inset shows for the whole of its step, in the film's own time — after the title card
    /// and with off-camera work taken out — or it appears over the wrong screen.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Lays_an_inset_over_the_whole_of_its_step_in_the_film_s_own_time()
    {
        var timeline = Timeline(
            new TimelineStepEntry(1, 1000, 1500, 3000),
            new TimelineStepEntry(2, 5000, 5500, 8000));
        var steps = Steps(
            new StepEntry(1, "action", null),
            new StepEntry(2, "still", null, Inset: new InsetEntry("image", "board.png")));

        var plan = FilmPlan.Build(timeline with { Takes = [timeline.Takes[0] with { Cuts = [new(3000, 5000)] }] }, steps, null, "en", 400, leadInMs: 2000);

        var inset = Assert.Single(plan.Insets!);
        Assert.Equal(2, inset.N);

        // Step 1 is 2000 ms of film after a 2000 ms card; the cut takes the gap out.
        Assert.Equal(4000, inset.AtMs);
        Assert.Equal(3000, inset.Ms);
    }

    /// <summary>
    /// Why: a plan with no inset must read exactly as it did before insets existed — the frozen
    /// conformance cases hold every renderer to it, byte for byte.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_plan_without_insets_says_nothing_about_them()
    {
        var plan = FilmPlan.Build(Timeline(new TimelineStepEntry(1, 0, 500, 1000)), Steps(new StepEntry(1, "action", null)), null, "en", 400);

        Assert.Null(plan.Insets);
        Assert.DoesNotContain("inset", Json.ToText(plan), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("clip\"", Json.ToText(plan), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Why: a picture that was to be taken during the run and was not (a run that was not filmed)
    /// must be left out rather than shown as an empty frame; one that was taken carries its file.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_out_a_capture_that_was_never_taken_and_carries_one_that_was()
    {
        var taken = new TimelineInsetEntry("insets/step-02.png", 400, 300, new TimelineMarkEntry(10, 20, 30, 40));
        var steps = Steps(
            new StepEntry(1, "action", null, Inset: new InsetEntry("capture")),
            new StepEntry(2, "action", null, Inset: new InsetEntry("capture")));

        var plan = FilmPlan.Build(
            Timeline(new TimelineStepEntry(1, 0, 500, 1000), new TimelineStepEntry(2, 1000, 1500, 2000, Inset: taken)),
            steps,
            null,
            "en",
            400);

        var inset = Assert.Single(plan.Insets!);
        Assert.Equal(2, inset.N);
        Assert.Equal(taken, inset.Captured);
    }

    // --- the cut -----------------------------------------------------------------------------------

    /// <summary>
    /// Why: the inset is laid on at the step's moment of the film. The graph runs before the title card
    /// is joined on, so the card's length has to come off — or every inset lands late by exactly the
    /// card. It is fully there for the whole step and fades out after it, so the step's still picture
    /// (taken at its very end when it waits for the narrator) never catches it half gone; and it must
    /// disappear when it ends (eof_action=pass), not freeze on its last frame.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Moves_the_inset_to_its_moment_before_the_card_and_lets_it_go_when_it_ends()
    {
        var graph = Graph([Layer(atMs: 4500, ms: 3000)], bumper: new BumperOptions("card.png", 2500));

        Assert.Contains("setpts=PTS-STARTPTS+2/TB[ins0]", graph);
        Assert.Contains("[shown][ins0]overlay=main_w-overlay_w-20:24:eof_action=pass[inset0]", graph);
        Assert.Contains("fade=t=in:st=0:d=0.25:alpha=1,fade=t=out:st=3:d=0.25:alpha=1", graph);
        Assert.Contains("[card][inset0]concat=", graph);
    }

    /// <summary>
    /// Why: a setting says where the frame is. Each position must land where
    /// it says, against the inset's size as ffmpeg made it — with the visible frame, not its shadow,
    /// the margin (32) away from each edge: the 12-pixel shadow round it, the picture lifted 4 pixels
    /// above its middle.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("top-right", "main_w-overlay_w-20:24")]
    [InlineData("top-left", "20:24")]
    [InlineData("bottom-right", "main_w-overlay_w-20:main_h-overlay_h-16")]
    [InlineData("bottom-left", "20:main_h-overlay_h-16")]
    [InlineData("left", "20:(main_h-overlay_h)/2")]
    [InlineData("right", "main_w-overlay_w-20:(main_h-overlay_h)/2")]
    public void Puts_the_inset_where_it_was_asked(string position, string expected)
        => Assert.Contains($"overlay={expected}:eof_action=pass[video]", Graph([Layer() with { Position = position }]));

    /// <summary>
    /// Why: the size is a share of the film's width, and a side panel may be taller than a corner
    /// picture — a corner must leave most of the film visible. The frame (4 + 1 pixels a side) comes
    /// out of that share, and a picture from a file is never grown past its own size.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Sizes_the_inset_as_a_share_of_the_film_and_keeps_a_corner_small()
    {
        Assert.Contains("scale=w='min(iw,566)':h='min(ih,584)':force_original_aspect_ratio=decrease", Graph([Layer() with { Size = 0.3 }]));
        Assert.Contains("scale=w='min(iw,758)':h='min(ih,1006)':force_original_aspect_ratio=decrease", Graph([Layer() with { Size = 0.4, Position = "right" }]));
    }

    /// <summary>
    /// Why: "show it on the living organism, in a frame, with highlighting" — the box round the element
    /// is drawn by ffmpeg in the picture's own pixels, thick enough to come out at the asked width.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Draws_the_highlight_box_in_the_picture_s_own_pixels_before_scaling()
    {
        // 566 wide (576 less the frame) from a 1152-wide picture is a little under half size, so a
        // 4-pixel line is drawn 9 pixels thick; what is round the element is darkened first.
        var graph = Graph([Layer() with { Highlight = new PixelRect(100, 50, 200, 40), PictureWidth = 1152, PictureHeight = 600 }]);

        Assert.Contains("drawbox=x=0:y=0:w=1152:h=41:color=black@0.2:t=fill", graph);
        Assert.Contains("drawbox=x=91:y=41:w=218:h=58:color=0xf43f5e:t=9,scale=w=566:h=294", graph);
    }

    /// <summary>
    /// Why: a caption is photographed as a picture (ffmpeg cannot set type without freetype and a
    /// font path) and stacked under the inset at the same width, as one card.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Stacks_the_caption_under_the_picture_as_one_card()
    {
        var graph = Graph([Layer() with { Caption = "caption.png" }]);

        Assert.Contains("[3:v]fps=30,scale=w='min(iw,566)'", graph);
        Assert.Contains("pad=566:ih:(ow-iw)/2:0:color=0xffffff[ins0content]", graph);
        Assert.Contains("[4:v]fps=30,scale=566:-2,setsar=1,format=rgba[ins0caption]", graph);
        Assert.Contains("[ins0content][ins0caption]vstack=inputs=2[ins0card]", graph);
    }

    /// <summary>
    /// Why: the frame is a thin border and a soft shadow, both switchable in look.inset; with both off
    /// the picture goes straight on.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Frames_the_inset_with_a_border_and_a_shadow_unless_told_not_to()
    {
        var framed = Graph([Layer()]);

        Assert.Contains("pad=iw+8:ih+8:4:4:color=0xffffff,pad=iw+2:ih+2:1:1:color=0xd0d7de,split[ins0top][ins0under]", framed);
        Assert.Contains("colorchannelmixer=rr=0:gg=0:bb=0:aa=0.3,pad=iw+24:ih+24:12:12", framed);
        Assert.Contains("[ins0shadow][ins0top]overlay=12:8,", framed);

        var bare = Graph([Layer()], look: new InsetLook { BorderPx = 0, OutlinePx = 0, Shadow = false, FadeMs = 0 });

        Assert.DoesNotContain("pad=iw+", bare);
        Assert.DoesNotContain("colorchannelmixer", bare);
        Assert.DoesNotContain("fade=", bare);
        Assert.Contains("[ins0card]setpts=PTS-STARTPTS+1/TB[ins0]", bare);
    }

    /// <summary>
    /// Why: ffmpeg refers to inputs by position. Insets are opened after the takes, the voice, the
    /// mark and the card — so a film with none is handed to ffmpeg exactly as before — and a looped
    /// still or clip needs -t or the encode never ends.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Opens_insets_after_everything_else_each_with_a_length()
    {
        var mark = Path.Combine(folder, "mark.png");
        var still = Path.Combine(folder, "still.png");
        var video = Path.Combine(folder, "loop.mp4");
        File.WriteAllBytes(mark, Png(2, 2));
        File.WriteAllBytes(still, Png(2, 2));
        File.WriteAllBytes(video, [0]);

        var cutter = new Cutter(new CutOptions
        {
            Watermark = new WatermarkOptions(mark, "bottom-right", 0.7, 6, 32),
            Insets = [Layer() with { File = still }, Layer(atMs: 3000) with { File = video, Video = true }],
        });

        var plan = Plan();
        var graph = cutter.Filters(plan, new Dictionary<int, int> { [1] = 0 });

        // Take 0, voice clips 1–2, mark 3, then the insets 4 and 5.
        Assert.Contains("[4:v]fps=30", graph);
        Assert.Contains("[5:v]fps=30", graph);
        Assert.Contains("[3:v]scale=-2:64", graph);
        Assert.Contains("[inset1][mark]overlay=", graph);

        var inputs = cutter.LayerInputs(plan);
        Assert.Equal(["-loop", "1", "-framerate", "30", "-t", "2.25", "-i", Path.GetFullPath(still)], inputs.Take(8));
        Assert.Equal(["-stream_loop", "-1", "-t", "2.25", "-i", Path.GetFullPath(video)], inputs.Skip(8));
    }

    /// <summary>
    /// Why: look.inset is read before anything is cut; a misspelt position or a colour ffmpeg would
    /// refuse must stop the run naming the setting, not fail deep inside a long encode.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Checks_look_inset_before_anything_is_cut()
    {
        var look = InsetLook.From(new InsetLookEntry { Position = " Left ", Border = "#abc" });

        Assert.Equal("left", look.Position);
        Assert.Equal("#aabbcc", look.Border);
        Assert.Throws<RenderException>(() => InsetLook.From(new InsetLookEntry { Position = "middle" }));
        Assert.Throws<RenderException>(() => InsetLook.From(new InsetLookEntry { Border = "white" }));
        Assert.Throws<RenderException>(() => InsetLook.From(new InsetLookEntry { Size = 2 }));
    }

    /// <summary>
    /// Why: a story names its pictures the way an assistant that made them would put them — straight
    /// into the assets folder; {assets}, {root} and absolute paths still mean what they say.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_a_bare_name_among_the_assets()
    {
        var paths = ProjectPaths.Defaults(folder);

        Assert.Equal(Path.Combine(paths.Assets, "board.png"), paths.Asset("board.png"));
        Assert.Equal(Path.Combine(paths.Assets, "slides", "a.png"), paths.Asset("slides/a.png"));
        Assert.Equal(Path.Combine(folder, "x.png"), paths.Asset("{root}/x.png"));
        Assert.Equal(Path.Combine(paths.Assets, "y.png"), paths.Asset("{assets}/y.png"));
    }

    /// <summary>
    /// Why: look.inset is a project setting; its defaults must leave an inset small, framed, in the
    /// top-right corner — and change no film that shows none.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_look_inset_from_cueline_json_with_sensible_defaults()
    {
        File.WriteAllText(
            Path.Combine(folder, ProjectConfig.FileName),
            """{ "look": { "inset": { "position": "bottom-left", "size": 0.25, "shadow": false } }, "guide": { "html": false } }""");

        var config = ProjectConfig.Load(folder);
        var defaults = new ProjectConfig();

        Assert.Equal("bottom-left", config.Look.Inset.Position);
        Assert.Equal(0.25, config.Look.Inset.Size);
        Assert.False(config.Look.Inset.Shadow);
        Assert.Equal(4, config.Look.Inset.BorderPx);
        Assert.False(config.Guide.Html);

        Assert.Equal("top-right", defaults.Look.Inset.Position);
        Assert.Equal(0.3, defaults.Look.Inset.Size);
        Assert.True(defaults.Guide.Html);
    }

    // --- helpers -----------------------------------------------------------------------------------

    private sealed class Showcase
    {
        private IEnumerable<Step> Story() =>
        [
            Step.Still().Cue("en", "A board.").Inset("{assets}/board.png", InsetPosition.BottomLeft, 0.25, "look.inset"),
            Step.Clip("intro.html", length: TimeSpan.FromSeconds(4)).Cue("en", "An animation."),
            Step.Do(() => Task.CompletedTask).Cue("en", "Live.").Inset(InsetSource.Capture(() => Task.FromResult(Picture()))),
        ];
    }

    private static string Graph(IReadOnlyList<InsetLayer> layers, BumperOptions? bumper = null, InsetLook? look = null)
        => new Cutter(new CutOptions { Insets = layers, Bumper = bumper, InsetLook = look ?? new InsetLook() })
            .Filters(Plan(), new Dictionary<int, int> { [1] = 0 });

    private static FilmPlan Plan()
        => new(
            [new FilmSegment(1, 0, 10_000)],
            [new PlacedClip(1, "a.wav", 0, 1000, "One."), new PlacedClip(1, "b.wav", 1400, 1000, "Two.")],
            [],
            10_000);

    private static InsetLayer Layer(int atMs = 1000, int ms = 2000)
        => new(1, atMs, ms, "inset.png", false, "top-right", 0.3);

    private static TimelineDocument Timeline(params TimelineStepEntry[] steps)
        => new("1", [new TimelineTakeEntry(1, "take.webm", 100_000, steps, [])]);

    private static StepsDocument Steps(params StepEntry[] steps)
        => new("1", "story", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "Story" }, steps);

    private static InsetPicture Picture() => InsetPicture.FromPng(Png(2, 1));

    /// <summary>The first 24 bytes of a PNG of a given size — all that is ever read of one here.</summary>
    private static byte[] Png(int width, int height)
    {
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0, 0, 0, 0, 0, 0];

        png[16] = (byte)(width >> 24);
        png[17] = (byte)(width >> 16);
        png[18] = (byte)(width >> 8);
        png[19] = (byte)width;
        png[20] = (byte)(height >> 24);
        png[21] = (byte)(height >> 16);
        png[22] = (byte)(height >> 8);
        png[23] = (byte)height;

        return png;
    }
}

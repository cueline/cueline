using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The filter graph ffmpeg is handed. Read as a string rather than by producing a film, because
/// every mistake here is about which stream feeds which — and those produce a film that renders
/// happily and looks wrong.
/// </summary>
public sealed class CutterTests
{
    [Fact]
    public void Scales_straight_to_the_output_when_there_is_no_mark()
    {
        var graph = Graph(null);

        Assert.Contains("fps=30[video]", graph);
        Assert.DoesNotContain("overlay", graph);
    }

    /// <summary>
    /// Laid on after the picture reaches its final size. Before it, a corner would be a corner of
    /// whatever the browser was recorded at, and the mark would sit inside the padding on any
    /// project whose capture and output differ.
    /// </summary>
    [Fact]
    public void Lays_the_mark_on_after_the_picture_is_its_final_size()
    {
        var graph = Graph(Mark());

        Assert.Contains("fps=30[shown]", graph);
        Assert.Contains("[shown][mark]overlay=", graph);
        Assert.EndsWith("[video]", graph.Split(';').First(f => f.Contains("overlay=")));
    }

    [Fact]
    public void Sizes_the_mark_against_the_film_rather_than_in_pixels()
        => Assert.Contains("scale=-2:64", Graph(Mark() with { HeightPercent = 6 }));

    /// <summary>Encoders refuse odd dimensions, and six per cent of 1080 is not even.</summary>
    [Fact]
    public void Keeps_the_mark_an_even_number_of_pixels_tall()
        => Assert.Contains("scale=-2:66", Graph(Mark() with { HeightPercent = 6.2 }));

    [Theory]
    [InlineData("bottom-right", "main_w-overlay_w-32:main_h-overlay_h-32")]
    [InlineData("bottom-left", "32:main_h-overlay_h-32")]
    [InlineData("top-right", "main_w-overlay_w-32:32")]
    [InlineData("top-left", "32:32")]
    public void Puts_the_mark_in_the_corner_it_was_asked_for(string position, string expected)
        => Assert.Contains($"overlay={expected}", Graph(Mark() with { Position = position }));

    /// <summary>
    /// A comma where ffmpeg expects a dot ends the argument early, and the whole render fails on
    /// a machine whose only difference is its locale.
    /// </summary>
    [Fact]
    public void Writes_opacity_the_way_ffmpeg_reads_it_whatever_the_machine_thinks()
    {
        // Commas separate one filter from the next, so the claim is about the number itself: a
        // decimal comma would end the argument early and ffmpeg would refuse the whole graph.
        var graph = Graph(Mark() with { Opacity = 0.45 });

        Assert.Contains("colorchannelmixer=aa=0.45", graph);
        Assert.DoesNotContain("aa=0,45", graph);
    }

    /// <summary>
    /// The mark comes after every take and every spoken clip, so its input number depends on how
    /// many of each there are. Off by one and ffmpeg lays a take over the film.
    /// </summary>
    [Fact]
    public void Numbers_the_mark_after_the_takes_and_the_clips()
    {
        var graph = Graph(Mark(), clips: 3, takes: 2);

        Assert.Contains("[5:v]scale=-2:64", graph);
    }

    // --- the title card ---------------------------------------------------------------------

    [Fact]
    public void Puts_the_card_in_front_of_the_film()
    {
        var graph = Graph(null, card: Card());

        Assert.Contains("[card][shown]concat=n=2:v=1:a=0[video]", graph);
    }

    /// <summary>
    /// The card is the brand's own business. A watermark stamped on a title screen is a logo on
    /// a logo — so the mark goes on the film first, and the card joins what is already marked.
    /// </summary>
    [Fact]
    public void Does_not_stamp_the_mark_on_the_card()
    {
        var graph = Graph(Mark(), card: Card());

        Assert.Contains("[shown][mark]overlay=", graph);
        Assert.Contains("[card][marked]concat=", graph);
    }

    /// <summary>
    /// The card is brought to the film's size the same way the picture is. Concat refuses streams
    /// that do not agree on size, frame rate and pixel aspect, and it says so in a sentence nobody
    /// connects to a title card.
    /// </summary>
    [Fact]
    public void Brings_the_card_to_the_same_size_and_rate_as_the_film()
    {
        var card = Graph(null, card: Card()).Split(';').First(f => f.EndsWith("[card]"));

        Assert.Contains("scale=1920:1080", card);
        Assert.Contains("setsar=1", card);
        Assert.Contains("fps=30", card);
    }

    /// <summary>
    /// The card comes after every take, every clip and the mark. Off by one and ffmpeg puts a take
    /// at the head of the film instead.
    /// </summary>
    [Fact]
    public void Numbers_the_card_last_of_all()
        => Assert.Contains("[6:v]scale=1920:1080", Graph(Mark(), clips: 3, takes: 2, card: Card()));

    // --- how it is written out --------------------------------------------------------------------

    [Fact]
    public void Says_what_the_project_asked_for()
    {
        var said = Encoding(new CutOptions { VideoCodec = "libx264", Preset = "slow", Crf = 14 });

        Assert.Contains("-c:v libx264", said);
        Assert.Contains("-preset slow", said);
        Assert.Contains("-crf 14", said);
    }

    /// <summary>
    /// A hardware encoder has neither of these. Hand h264_nvenc a <c>-crf</c> and it refuses the
    /// whole command, so leaving them out has to be sayable rather than only settable to something.
    /// </summary>
    [Fact]
    public void Says_nothing_about_what_the_project_left_out()
    {
        var said = Encoding(new CutOptions { VideoCodec = "h264_nvenc", Preset = null, Crf = null });

        Assert.Contains("-c:v h264_nvenc", said);
        Assert.DoesNotContain("-preset", said);
        Assert.DoesNotContain("-crf", said);
    }

    /// <summary>
    /// Last of all, before the output. ffmpeg takes the final word for most options, so an escape
    /// hatch placed earlier would be overruled by the very settings it exists to replace.
    /// </summary>
    [Fact]
    public void Puts_the_escape_hatch_last_and_the_file_after_it()
    {
        var said = Encoding(new CutOptions { Crf = null, ExtraArgs = ["-cq", "20", "-rc", "vbr"] });

        Assert.Contains("-cq 20 -rc vbr a-story-en.mp4", said);
    }

    /// <summary>
    /// Forced whatever anyone asked for. Without it Safari and a good deal of hardware show a black
    /// rectangle, and that is the kind of thing only ever discovered by somebody else.
    /// </summary>
    [Fact]
    public void Never_lets_a_project_talk_it_out_of_a_format_players_can_read()
        => Assert.Contains("-pix_fmt yuv420p", Encoding(new CutOptions { ExtraArgs = ["-x", "y"] }));

    /// <summary>
    /// Why: films showed banding and blocking in the dark gradients of boards. The defaults are where
    /// that is fixed for everyone who never touches "encoding": crf 10, the slow preset, and x264 tuned
    /// for dark, flat areas with a lighter deblocking filter that keeps the browser's dither.
    /// </summary>
    [Fact]
    public void Encodes_at_high_quality_and_against_banding_by_default()
    {
        var said = Encoding(new CutOptions());

        Assert.Contains("-c:v libx264 -preset slow -crf 10 -x264-params aq-mode=3:aq-strength=1.3:deblock=-2,-2:psy-rd=1.0,0.25", said);
    }

    /// <summary>
    /// The project's own x264 tuning is the project's: one -x264-params after ours would replace it
    /// whole, so ours is left out rather than half-overruled.
    /// </summary>
    [Theory]
    [InlineData("-x264-params", "aq-mode=2")]
    [InlineData("-x264opts", "aq-mode=1")]
    [InlineData("-aq-mode", "1")]
    public void Leaves_x264_tuning_to_a_project_that_does_its_own(string option, string value)
    {
        var said = Encoding(new CutOptions { ExtraArgs = [option, value] });

        Assert.DoesNotContain("aq-mode=3", said);
        Assert.Contains($"{option} {value} a-story-en.mp4", said);
    }

    /// <summary>
    /// Only libx264 knows -x264-params; a hardware encoder handed it refuses the whole command.
    /// </summary>
    [Theory]
    [InlineData("h264_nvenc")]
    [InlineData("libx265")]
    public void Says_nothing_about_x264_to_another_encoder(string codec)
        => Assert.DoesNotContain("-x264-params", Encoding(new CutOptions { VideoCodec = codec, Preset = null, Crf = null }));

    /// <summary>
    /// Why: a player shows the first frame at a far lower resolution while the film loads, and a film
    /// opening on a picture looked pixelated and frozen. Every film comes up out of
    /// black, laid over its opening, so nothing after it moves.
    /// </summary>
    [Fact]
    public void Every_film_comes_up_out_of_black_without_moving_anything()
    {
        var graph = "[0:v]trim=start=0:end=1[video]";

        Assert.Equal($"{graph};[video]fade=t=in:st=0:d=0.3[opened]", Cutter.FromBlack(graph));
        Assert.Equal("[opened]", Cutter.OpenedLabel);
    }

    /// <summary>The project file's defaults are the cut's: one set of numbers, not two that drift apart.</summary>
    [Fact]
    public void The_project_and_the_cut_agree_on_the_defaults()
    {
        var project = new Cueline.Artifacts.EncodingEntry();
        var cut = new CutOptions();

        Assert.Equal((cut.VideoCodec, cut.Preset, cut.Crf), (project.Codec, project.Preset, project.Crf));
        Assert.Equal(("libx264", "slow", 10), (project.Codec, project.Preset, project.Crf));
    }

    private static string Encoding(CutOptions options)
        => string.Join(' ', new Cutter(options).Encoding(30_000, "a-story-en.mp4"));

    // --- material -------------------------------------------------------------------------------

    private static WatermarkOptions Mark()
        => new("logo.png", "bottom-right", 0.7, 6, 32);

    /// <summary>
    /// Why: ffmpeg 9.1 made another AAC coder the default, one that never ends on mono sound following
    /// silence, so a render hangs unless the coder is named.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Names_the_aac_coder_rather_than_taking_the_one_ffmpeg_defaults_to()
    {
        var arguments = new Cutter().AudioEncoding();

        Assert.Equal(["-c:a", "aac", "-aac_coder", "twoloop"], arguments.Take(4));
    }

    private static BumperOptions Card() => new("card.png", 2500);

    private static string Graph(
        WatermarkOptions? watermark,
        int clips = 0,
        int takes = 1,
        BumperOptions? card = null)
    {
        var cutter = new Cutter(new CutOptions
        {
            Width = 1920,
            Height = 1080,
            Watermark = watermark,
            Bumper = card,
        });

        var segments = Enumerable.Range(0, takes)
            .Select(t => new FilmSegment(t, 0, 1000))
            .ToList();

        var placed = Enumerable.Range(0, clips)
            .Select(i => new PlacedClip(i + 1, $"voice/en/{i}.wav", i * 500, 400, "said"))
            .ToList();

        var plan = new FilmPlan(segments, placed, [], takes * 1000);
        var inputs = Enumerable.Range(0, takes).ToDictionary(t => t, t => t);

        return cutter.Filters(plan, inputs);
    }
}

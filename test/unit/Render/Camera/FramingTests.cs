using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// How a close-up is framed. Plain arithmetic, so it can be argued about without producing a film
/// and squinting at it.
/// </summary>
public sealed class FramingTests
{
    [Fact]
    public void Shows_nothing_in_particular_when_the_step_touched_nothing()
    {
        Assert.Null(Framing.For(null, 1920, 1080));
        Assert.Null(Framing.For([], 1920, 1080));
    }

    [Fact]
    public void Frames_a_small_control_on_what_it_touched()
    {
        var shot = Framing.For([new TimelineMarkEntry(900, 500, 120, 40)], 1920, 1080);

        Assert.NotNull(shot);
        Assert.InRange(shot!.Value.X + (shot.Value.Width / 2), 900, 1020);
        Assert.InRange(shot.Value.Y + (shot.Value.Height / 2), 500, 540);
    }

    /// <summary>
    /// The film's shape, whatever shape the thing on screen was. A crop of a different shape would
    /// be stretched back to the film's, and a stretched close-up reads as a fault rather than as
    /// emphasis.
    /// </summary>
    [Fact]
    public void Keeps_the_shape_of_the_film()
    {
        var shot = Framing.For([new TimelineMarkEntry(900, 500, 300, 20)], 1920, 1080)!.Value;

        Assert.InRange(shot.Width / (double)shot.Height, 1920 / 1080.0 - 0.02, 1920 / 1080.0 + 0.02);
    }

    /// <summary>
    /// The whole of what the step touched. A step that fills five fields down a page is one shot
    /// wide enough for all of them, not a camera chasing each in turn.
    /// </summary>
    [Fact]
    public void Frames_everything_the_step_touched_rather_than_the_last_thing()
    {
        var shot = Framing.For(
            [new TimelineMarkEntry(200, 200, 100, 40), new TimelineMarkEntry(600, 300, 100, 40)],
            1920,
            1080)!.Value;

        Assert.True(shot.X <= 200, $"the frame starts at {shot.X}, past the first thing it touched");
        Assert.True(shot.X + shot.Width >= 700, "the frame ends before the last thing it touched");
    }

    /// <summary>
    /// A step spread across the whole page has nothing a close-up would help with, and cutting to
    /// one costs an encode and a jump for no visible gain.
    /// </summary>
    [Fact]
    public void Leaves_the_shot_alone_when_the_step_covered_the_screen()
        => Assert.Null(Framing.For([new TimelineMarkEntry(40, 40, 1840, 1000)], 1920, 1080));

    /// <summary>
    /// Never nearer than half the width. Past that a recording made at ordinary size is being
    /// enlarged rather than cropped, and it looks like exactly that.
    /// </summary>
    [Fact]
    public void Never_gets_closer_than_it_can_afford_to()
    {
        var shot = Framing.For([new TimelineMarkEntry(950, 530, 20, 20)], 1920, 1080)!.Value;

        Assert.True(shot.Width >= 960, $"the frame is {shot.Width} wide, which is closer than half");
    }

    /// <summary>
    /// A control in the corner cannot be centred without framing pixels that do not exist, so the
    /// frame stops at the edge and the control sits off-centre. The alternative is a black margin.
    /// </summary>
    [Fact]
    public void Stays_inside_the_picture_at_the_corners()
    {
        var shot = Framing.For([new TimelineMarkEntry(0, 0, 60, 30)], 1920, 1080)!.Value;

        Assert.Equal(0, shot.X);
        Assert.Equal(0, shot.Y);

        var far = Framing.For([new TimelineMarkEntry(1860, 1040, 60, 40)], 1920, 1080)!.Value;

        Assert.True(far.X + far.Width <= 1920, "the frame runs off the right of the picture");
        Assert.True(far.Y + far.Height <= 1080, "the frame runs off the bottom of the picture");
    }

    /// <summary>Encoders refuse odd dimensions, and every number here is one ffmpeg is handed.</summary>
    [Fact]
    public void Gives_ffmpeg_numbers_it_will_accept()
    {
        var shot = Framing.For([new TimelineMarkEntry(901, 501, 121, 41)], 1920, 1080)!.Value;

        Assert.Equal(0, shot.X % 2);
        Assert.Equal(0, shot.Y % 2);
        Assert.Equal(0, shot.Width % 2);
        Assert.Equal(0, shot.Height % 2);
    }

    /// <summary>A control needs its surroundings to be findable; a picture of a button is not one.</summary>
    [Fact]
    public void Leaves_room_around_what_it_frames()
    {
        var shot = Framing.For([new TimelineMarkEntry(900, 500, 120, 40)], 1920, 1080)!.Value;

        Assert.True(shot.X < 900, "the frame is tight to the left edge of the thing it shows");
        Assert.True(shot.X + shot.Width > 1020, "the frame is tight to the right edge");
    }
}

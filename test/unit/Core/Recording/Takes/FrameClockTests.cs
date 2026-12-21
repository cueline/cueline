namespace Cueline.Tests;

/// <summary>
/// How the frames a browser sends, whenever it sends them, are laid on the film's steady clock — and
/// what is counted about how well it kept up. No browser here: the frames are moments made up.
/// </summary>
public sealed class FrameClockTests
{
    /// <summary>
    /// Why: a browser painting 60 times a second, recorded at 30, has to give every place on the
    /// clock a picture of its own — nothing repeated, so nothing jerks — and drop the rest.
    /// </summary>
    [Fact]
    public void Gives_every_place_its_own_picture_when_the_browser_paints_faster_than_the_film()
    {
        var clock = new FrameClock(30);
        var written = 0;

        for (var i = 0; i < 120; i++)
        {
            var (repeat, write) = clock.Arrive(1000 + i / 60.0);

            Assert.Equal(0, repeat);

            if (write)
                written++;
        }

        Assert.Equal(60, written);
        Assert.Equal(60, clock.Written);
        Assert.Equal(0, clock.Summary().Repeated);
        Assert.Equal(60, clock.Summary().Dropped);
        Assert.Equal(120, clock.Summary().Received);
    }

    /// <summary>
    /// Why: a stall under load showed in films as a freeze. The wait is filled with the last picture —
    /// the file keeps the page's clock — and the longest one is counted, for the log.
    /// </summary>
    [Fact]
    public void Repeats_the_last_picture_over_a_stall_and_counts_the_longest_wait()
    {
        var clock = new FrameClock(30);

        clock.Arrive(10.0);
        clock.Arrive(10.05);

        var (repeat, write) = clock.Arrive(10.35);

        Assert.Equal(8, repeat);
        Assert.True(write);
        Assert.Equal(new RecordedFrames(30, 3, 0, 8, TimeSpan.FromMilliseconds(300)), clock.Summary());
    }

    /// <summary>
    /// Why: the file lasts as long as the take did, so the last picture is held to the end — but
    /// never for a minute or more, which only a browser counting from elsewhere would ask for.
    /// </summary>
    [Fact]
    public void Holds_the_last_picture_to_the_end_but_not_for_ever()
    {
        var clock = new FrameClock(25);

        Assert.Equal(0, clock.HoldUntil(5));

        clock.Arrive(100);

        Assert.Equal(49, clock.HoldUntil(102));
        Assert.Equal(50, clock.Written);
        Assert.Equal(0, clock.HoldUntil(100_000));
    }
}

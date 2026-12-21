using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// Finding the clapperboard in a recording. The pixels are made up here on purpose: what is being
/// argued is the rule for reading them, and that should be arguable without producing a film.
/// </summary>
public sealed class SlateTests
{
    private static readonly (byte R, byte G, byte B) Card = SlateCard.Rgb;

    [Fact]
    public void Finds_the_last_frame_the_card_was_still_up()
        => Assert.Equal(2, SlateFinder.LastFrameShowing(Frames(Card, Card, Card, Screen), Card));

    [Fact]
    public void Says_nothing_when_the_card_never_made_it_into_the_file()
        => Assert.Equal(-1, SlateFinder.LastFrameShowing(Frames(Screen, Screen), Card));

    /// <summary>
    /// The card is up once, at the head. An application that later fills the screen with this
    /// colour — a splash, a transition, a page of artwork — would otherwise be taken for it, and
    /// the film pinned to a moment minutes from the right one.
    /// </summary>
    [Fact]
    public void Ignores_the_colour_turning_up_again_later()
        => Assert.Equal(1, SlateFinder.LastFrameShowing(Frames(Card, Card, Screen, Card, Card), Card));

    /// <summary>
    /// The card leaves as one frame, not as a fade: it is removed from the page rather than faded
    /// out, so the frame after the last matching one is already the application.
    /// </summary>
    [Fact]
    public void Takes_the_card_down_between_two_frames()
        => Assert.Equal(0, SlateFinder.LastFrameShowing(Frames(Card, Screen, Screen), Card));

    /// <summary>
    /// The picture goes through a video encoder before anyone reads it, so a screen that was
    /// exactly this colour arrives very nearly so. A search that insisted on the exact value would
    /// find nothing and stop every render.
    /// </summary>
    [Fact]
    public void Allows_for_what_the_encoder_did_to_the_colour()
        => Assert.Equal(0, SlateFinder.LastFrameShowing(Frames((0xF4, 0x0A, 0xEE), Screen), Card));

    /// <summary>
    /// And not so much that an ordinary screen matches. This is a strong pink; being lenient enough
    /// to accept it would mean pinning films to whatever happened to be on screen.
    /// </summary>
    [Fact]
    public void Does_not_mistake_a_colour_that_is_merely_nearby()
        => Assert.Equal(-1, SlateFinder.LastFrameShowing(Frames((0xE0, 0x40, 0xD0), Screen), Card));

    /// <summary>
    /// A trailing byte or two is what a stream cut short looks like. Reading past the end of the
    /// last whole frame would be a crash in the middle of a render.
    /// </summary>
    [Fact]
    public void Ignores_a_frame_that_did_not_arrive_whole()
        => Assert.Equal(0, SlateFinder.LastFrameShowing([Card.R, Card.G, Card.B, Card.R], Card));

    /// <summary>
    /// Why this test exists: the card was reported where its last frame <b>began</b>, a whole frame
    /// before it was actually gone, and that frame's worth of error pulled the first step of every
    /// film towards the card — on real takes the margin was only 11 to 29 ms, so it showed as pink
    /// flashes at the head of films. The moment the card is gone is the end of its last frame.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reports_the_card_gone_at_the_end_of_its_last_frame_not_at_its_start()
    {
        // Three samples of card: at a hundred a second it is up for 0-30 ms and gone at 30.
        var last = SlateFinder.LastFrameShowing(Frames(Card, Card, Card, Screen), Card);

        Assert.Equal(30, SlateFinder.EndOfCard(last, 100));
        Assert.Equal(120, SlateFinder.EndOfCard(last, 25));
    }

    /// <summary>
    /// Why this test exists: a recording with no card must still say so, and not be turned into
    /// "gone at the end of frame minus one" — which would be a made-up offset of zero.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reports_nothing_when_there_was_no_card_to_end()
        => Assert.Null(SlateFinder.EndOfCard(-1, SlateFinder.SamplesPerSecond));

    /// <summary>
    /// Why this test exists: on CI the film opened on whole steps of magenta, because the search
    /// stopped at the first frame of the card that did not match and called that the card coming
    /// down. A frame or two missing from the middle of a card held for seconds is a glitch in the
    /// recording; the card is down only where it stays down.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Looks_past_a_stray_frame_in_the_middle_of_the_card()
        => Assert.Equal(4, SlateFinder.LastFrameShowing(
            Frames(Card, Card, Screen, Card, Card, Screen, Screen, Screen), Card, toleratedGap: 2));

    /// <summary>
    /// Why this test exists: looking past a gap must not turn into looking for the colour anywhere.
    /// The application painting it again after the card has been down for longer than the gap
    /// allowed is not the card, and the film must not be pinned to it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Still_ignores_the_colour_coming_back_after_the_card_stayed_down()
        => Assert.Equal(1, SlateFinder.LastFrameShowing(
            Frames(Card, Card, Screen, Screen, Screen, Card, Card), Card, toleratedGap: 2));

    /// <summary>
    /// Why this test exists: the limit is a limit, not roughly one. A gap exactly as long as the
    /// tolerance is bridged; one sample longer is the card down — so neither side of the rule can
    /// drift by one without a test saying so.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Bridges_a_gap_exactly_as_long_as_allowed_and_no_longer()
    {
        Assert.Equal(3, SlateFinder.LastFrameShowing(Frames(Card, Screen, Screen, Card), Card, toleratedGap: 2));
        Assert.Equal(0, SlateFinder.LastFrameShowing(Frames(Card, Screen, Screen, Screen, Card), Card, toleratedGap: 2));
    }

    /// <summary>
    /// Why this test exists: bridging works both ways. A stale frame of the card written just after
    /// it came down is bridged too and moves every step late by up to the gap, which no check
    /// notices — so the gap must cover a few recorder frames (the one seen on CI was 40 ms) and stay
    /// under a quarter of a second, below the pause the run takes after the card.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Allows_a_gap_of_a_few_frames_and_no_more()
    {
        Assert.InRange(SlateFinder.ToleratedGapMs, 120, 250);
        Assert.True(SlateFinder.ToleratedGapMs < SlateCard.SettleAfterMs);
    }

    private static readonly (byte R, byte G, byte B) Screen = (0xEE, 0xF0, 0xF4);

    private static byte[] Frames(params (byte R, byte G, byte B)[] frames)
        => [.. frames.SelectMany(f => new[] { f.R, f.G, f.B })];
}

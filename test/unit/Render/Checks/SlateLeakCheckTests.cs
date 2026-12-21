using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The last line of defence against the clapperboard in a finished film. The pixels are made up
/// here, so the rule for reading them can be argued without cutting a film; the same rule run on
/// real encoded clips is in <see cref="SlateOnFilmTests"/>.
/// </summary>
public sealed class SlateLeakCheckTests
{
    private const int Cells = 10;

    private static readonly (byte R, byte G, byte B) Card = (0xFF, 0x00, 0xFF);

    private static readonly (byte R, byte G, byte B) Screen = (0xEE, 0xF0, 0xF4);

    /// <summary>
    /// Why this test exists: a frame of the card at the head of a take is the defect that was
    /// reported — pink flashes in films — and the check has to catch the plain case: one frame of
    /// card, then the application.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Catches_a_frame_of_the_card_followed_by_the_application()
        => Assert.Equal(
            [0],
            SlateLeakCheck.FlashFrames(Frames(All(Card), All(Screen), All(Screen), All(Screen)), Cells, later: 2));

    /// <summary>
    /// Why this test exists: the flashes were described as see-through — the card blended into the
    /// application by the encoder, or caught half gone. Half the card over a light screen and half
    /// over a dark one (#110E1A) must both be caught, not only pure magenta.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Catches_the_card_seen_through_a_light_or_a_dark_application()
    {
        Assert.True(SlateLeakCheck.Flashed(247, 120, 250, 238, 240, 244));
        Assert.True(SlateLeakCheck.Flashed(136, 7, 140, 0x11, 0x0E, 0x1A));
    }

    /// <summary>
    /// Why this test exists: the check stops the render, so an application that is simply fuchsia
    /// must never trip it — Tailwind's fuchsia-500 #D946EF and fuchsia-600 #C026D3, or a pink to
    /// violet gradient #F472B6 → #6D28D9. A colour that stays is not a flash.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_an_application_that_stays_fuchsia_alone()
    {
        Assert.False(SlateLeakCheck.Flashed(0xD9, 0x46, 0xEF, 0xD9, 0x46, 0xEF));
        Assert.False(SlateLeakCheck.Flashed(0xC0, 0x26, 0xD3, 0xC0, 0x26, 0xD3));
        Assert.False(SlateLeakCheck.Flashed(0xF4, 0x72, 0xB6, 0xF4, 0x72, 0xB6));

        var fuchsia = All((0xD9, 0x46, 0xEF));

        Assert.Empty(SlateLeakCheck.FlashFrames(Frames(fuchsia, fuchsia, fuchsia, fuchsia), Cells, later: 2));
    }

    /// <summary>
    /// Why this test exists: the card fills the screen; a magenta toast or logo leaving a corner of
    /// it does not, and must not stop a render.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_a_small_magenta_change_alone()
    {
        var logo = Enumerable.Repeat(Card, 3).Concat(Enumerable.Repeat(Screen, Cells - 3)).ToArray();

        Assert.Empty(SlateLeakCheck.FlashFrames(Frames(logo, All(Screen), All(Screen)), Cells, later: 2));
    }

    /// <summary>
    /// Why this test exists: the card is only ever up before a take's first step, so the check looks
    /// at the head of every take — a little before it, because the cut itself is the arithmetic
    /// being checked; never inside the title card, whose own colours fading out are not the card;
    /// and across the first second of the take even when the take was cut into several segments.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Looks_at_the_first_second_of_every_take_and_not_at_the_title_card()
    {
        var plan = new FilmPlan(
            [
                new FilmSegment(0, 100, 400),
                new FilmSegment(0, 3000, 5000),
                new FilmSegment(1, 200, 700),
            ],
            [],
            [],
            DurationMs: 3000 + 300 + 2000 + 500);

        Assert.Equal(
            [(3000, 3000 + 1000 + SlateLeakCheck.CompareAfterMs), (5300 - SlateLeakCheck.LookBeforeMs, 5800)],
            SlateLeakCheck.Windows(plan));
    }

    private static (byte R, byte G, byte B)[] All((byte R, byte G, byte B) colour)
        => [.. Enumerable.Repeat(colour, Cells)];

    private static byte[] Frames(params (byte R, byte G, byte B)[][] frames)
        => [.. frames.SelectMany(f => f).SelectMany(c => new[] { c.R, c.G, c.B })];
}

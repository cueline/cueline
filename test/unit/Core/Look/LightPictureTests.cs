namespace Cueline.Tests;

/// <summary>
/// The light a desktop story draws over the picture, as pixels — checked against the numbers the
/// browser's <c>look.js</c> uses, so a desktop film and a web film of one product look alike.
/// </summary>
public sealed class LightPictureTests
{
    private const int Width = 200;
    private const int Height = 120;

    /// <summary>
    /// Why: "dim" on a desktop has to look like "dim" in a browser — black at 45 % everywhere but a
    /// clear hole six pixels larger than the control on every side, with rounded corners — or films
    /// of one product change their look depending on where they were recorded.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Dim_darkens_everything_but_a_padded_rounded_hole_round_the_target()
    {
        var pixels = new int[Width * Height];

        LightPicture.Dim(Width, Height, new TargetBox(60, 40, 50, 30), pixels);

        var sheet = (int)Math.Round(0.45 * 255);

        // Far away: the sheet, black and 45 % opaque — premultiplied black is alpha alone.
        Assert.Equal(sheet << 24, At(pixels, 5, 5));
        Assert.Equal(sheet << 24, At(pixels, 190, 110));

        // Inside the control and inside the padding: clear.
        Assert.Equal(0, At(pixels, 85, 55));
        Assert.Equal(0, At(pixels, 56, 55));
        Assert.Equal(0, At(pixels, 85, 36));

        // Beyond the padding: dark again.
        Assert.Equal(sheet << 24, At(pixels, 52, 55));
        Assert.Equal(sheet << 24, At(pixels, 85, 32));

        // The corner of the padded box is rounded: its very corner pixel is dark, not clear.
        Assert.Equal(sheet << 24, At(pixels, 54, 34));

        Assert.All(pixels, p => Assert.Equal(0, p & 0x00FFFFFF));
    }

    /// <summary>
    /// Why: "outline" on a desktop has to be the browser's red frame — rgb(255, 59, 48) nearly opaque
    /// round the padded box, a faint wash inside, and nothing at all away from it, so the rest of the
    /// picture stays untouched (which is what keeps those films small).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Outline_draws_a_red_frame_round_the_padded_box_and_nothing_elsewhere()
    {
        var pixels = new int[Width * Height];

        LightPicture.Outline(Width, Height, new TargetBox(60, 40, 50, 30), pixels);

        // On the frame (the padded box's left edge is at 54; the frame is three pixels wide).
        var frame = At(pixels, 55, 55);
        var alpha = (frame >>> 24) & 0xFF;

        Assert.InRange(alpha, 230, 245);
        Assert.Equal(255 * alpha / 255, (frame >> 16) & 0xFF, tolerance: 2);
        Assert.Equal(59 * alpha / 255, (frame >> 8) & 0xFF, tolerance: 2);
        Assert.Equal(48 * alpha / 255, frame & 0xFF, tolerance: 2);

        // Inside: a faint wash.
        Assert.InRange((At(pixels, 85, 55) >>> 24) & 0xFF, 10, 20);

        // Away from it: nothing.
        Assert.Equal(0, At(pixels, 5, 5));
        Assert.Equal(0, At(pixels, 190, 110));
    }

    /// <summary>
    /// Why: the light moves and fades on CSS's "ease-out" in the browser; the desktop must follow the
    /// same curve — starting fast, settling slowly, and landing exactly where it was sent.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_light_moves_on_the_browsers_ease_out_curve()
    {
        Assert.Equal(0, LightPicture.EaseOut(0));
        Assert.Equal(1, LightPicture.EaseOut(1));
        Assert.Equal(1, LightPicture.EaseOut(2));

        // cubic-bezier(0, 0, .58, 1) at half time is about 0.68 of the way.
        Assert.Equal(0.68, LightPicture.EaseOut(0.5), 2);
        Assert.True(LightPicture.EaseOut(0.25) > 0.25);
    }

    private static int At(int[] pixels, int x, int y) => pixels[(y * Width) + x];
}

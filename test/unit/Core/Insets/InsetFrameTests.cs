namespace Cueline.Tests;

/// <summary>Placing a photographed inset on the page it was taken from — the same arithmetic for every engine.</summary>
public sealed class InsetFrameTests
{
    private static readonly InsetPicture Shot = new([], Width: 400, Height: 200);

    /// <summary>Why: a page shown at twice its size gives twice the pixels; the inset is never blown up past what the page showed.</summary>
    [Fact]
    public void The_density_is_the_pictures_pixels_per_page_pixel()
        => Assert.Equal(2, InsetFrame.Of(Shot, left: 0, top: 0, width: 200, marked: null).Density);

    /// <summary>Why: the boxed element is drawn in the picture's own pixels, from where the picture starts on the page.</summary>
    [Fact]
    public void The_marked_element_is_boxed_in_the_pictures_pixels()
    {
        var placed = InsetFrame.Of(Shot, left: 100, top: 50, width: 200, marked: (110.2, 60, 30, 20.4));

        Assert.Equal(new PixelRect(20, 20, 60, 41), placed.Highlight);
    }

    /// <summary>Why: with nothing marked there is no box, and the picture itself is untouched.</summary>
    [Fact]
    public void Nothing_marked_draws_no_box()
    {
        var placed = InsetFrame.Of(Shot, left: 0, top: 0, width: 400, marked: null);

        Assert.Null(placed.Highlight);
        Assert.Equal((Shot.Width, Shot.Height), (placed.Width, placed.Height));
    }

    /// <summary>Why: a picture whose width on the page is unknown (zero) is taken at one to one, never divided by zero.</summary>
    [Fact]
    public void An_unknown_width_is_taken_at_one_to_one()
        => Assert.Equal(1, InsetFrame.Of(Shot, left: 0, top: 0, width: 0, marked: null).Density);
}

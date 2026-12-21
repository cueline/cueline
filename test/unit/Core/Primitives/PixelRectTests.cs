namespace Cueline.Tests;

/// <summary>The one rectangle of whole pixels: an inset's box, a window on the screen.</summary>
public sealed class PixelRectTests
{
    /// <summary>Why: two rectangles of the same place are one value, as the inset's box is compared in tests and plans.</summary>
    [Fact]
    public void Is_equal_by_its_edges()
    {
        Assert.Equal(new PixelRect(1, 2, 3, 4), new PixelRect(1, 2, 3, 4));
        Assert.NotEqual(new PixelRect(1, 2, 3, 4), new PixelRect(1, 2, 3, 5));
    }

    /// <summary>
    /// Why: a window over the recorded picture is one that shares a pixel with it; one that only touches
    /// its edge, or has no size, is not.
    /// </summary>
    [Theory]
    [InlineData(10, 10, 20, 20, true)]
    [InlineData(-5, -5, 10, 10, true)]
    [InlineData(100, 0, 10, 10, false)]
    [InlineData(0, 100, 10, 10, false)]
    [InlineData(10, 10, 0, 20, false)]
    [InlineData(10, 10, 20, 0, false)]
    public void Overlaps_only_when_a_pixel_is_shared(int x, int y, int width, int height, bool overlaps)
    {
        var picture = new PixelRect(0, 0, 100, 100);
        var other = new PixelRect(x, y, width, height);

        Assert.Equal(overlaps, other.Overlaps(picture));
        Assert.Equal(overlaps, picture.Overlaps(other));
    }
}

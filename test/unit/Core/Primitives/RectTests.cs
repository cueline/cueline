namespace Cueline.Tests;

/// <summary>A rectangle in pixels that may fall between them, as the camera works one out on the film.</summary>
public sealed class RectTests
{
    /// <summary>Why: the camera keeps every box of a step in view, so it frames the smallest one holding them all.</summary>
    [Fact]
    public void Unites_boxes_into_the_smallest_one_holding_them()
    {
        var all = Rect.Union([new Rect(10, 20, 30, 40), new Rect(5.5, 50, 10, 30), new Rect(35, 15, 20, 5)]);

        Assert.Equal(new Rect(5.5, 15, 49.5, 65), all);
    }

    /// <summary>Why: one box is its own union.</summary>
    [Fact]
    public void Unites_one_box_into_itself()
        => Assert.Equal(new Rect(1.25, 2, 3, 4), Rect.Union([new Rect(1.25, 2, 3, 4)]));

    /// <summary>Why: no list is a mistake of the caller, said as one.</summary>
    [Fact]
    public void Refuses_no_list()
        => Assert.Throws<ArgumentNullException>(() => Rect.Union(null!));
}

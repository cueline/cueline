using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>One inset as the cut lays it over the film: the step's own settings, or the project's look.</summary>
public sealed class InsetLayerTests
{
    [Fact]
    public void Takes_the_projects_look_where_the_step_says_nothing()
    {
        var placed = new PlacedInset(2, 1000, 3000, new InsetEntry("still"));

        var layer = InsetLayer.For(placed, new InsetLook(), "inset.png");

        Assert.Equal(new InsetLayer(2, 1000, 3000, "inset.png", false, "top-right", 0.3), layer);
    }

    [Fact]
    public void Takes_the_steps_own_place_size_and_what_was_captured()
    {
        var placed = new PlacedInset(
            1, 0, 500,
            new InsetEntry("video", Position: "left", Size: 0.5),
            new TimelineInsetEntry("inset.mp4", 640, 360, new TimelineMarkEntry(1, 2, 3, 4), Density: 2));

        var layer = InsetLayer.For(placed, new InsetLook(), "inset.mp4", "A caption");

        Assert.True(layer.Video);
        Assert.Equal(("left", 0.5), (layer.Position, layer.Size));
        Assert.Equal(new PixelRect(1, 2, 3, 4), layer.Highlight);
        Assert.Equal((640, 360, 2.0), (layer.PictureWidth!.Value, layer.PictureHeight!.Value, layer.Density));
        Assert.Equal("A caption", layer.Caption);
    }

    [Fact]
    public void A_density_that_says_nothing_counts_as_one()
    {
        var placed = new PlacedInset(1, 0, 500, new InsetEntry("still"), new TimelineInsetEntry("i.png", 10, 10, Density: 0));

        Assert.Equal(1, InsetLayer.For(placed, new InsetLook(), "i.png").Density);
    }

    /// <summary>Why: checked where the misspelling still has a name to it, not deep in the filter graph.</summary>
    [Fact]
    public void A_place_nobody_can_find_is_refused_by_name()
    {
        var placed = new PlacedInset(1, 0, 500, new InsetEntry("still", Position: "middle"));

        var thrown = Assert.Throws<RenderException>(() => InsetLayer.For(placed, new InsetLook(), "i.png"));

        Assert.Contains("\"middle\"", thrown.Message, StringComparison.Ordinal);
    }
}

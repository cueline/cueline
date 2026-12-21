using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// The zoom: a window recorded smaller than the film and scaled up, so the application is shown at
/// the size it was made for.
/// </summary>
public sealed class CaptureZoomTests
{
    [Fact]
    public void Records_at_the_size_of_the_film_when_nothing_is_zoomed()
    {
        var capture = new CaptureEntry();

        Assert.Equal((1920, 1080), (capture.RecordedWidth, capture.RecordedHeight));
    }

    [Fact]
    public void Records_a_smaller_window_by_the_zoom_and_keeps_the_film_its_size()
    {
        var capture = new CaptureEntry { Zoom = 1.5 };

        Assert.Equal((1280, 720), (capture.RecordedWidth, capture.RecordedHeight));
        Assert.Equal((1920, 1080), (capture.Width, capture.Height));
    }

    /// <summary>The encoder refuses an odd size, so a zoom that does not divide evenly is rounded to one.</summary>
    [Fact]
    public void Rounds_the_recorded_size_to_an_even_number()
        => Assert.Equal(0, new CaptureEntry { Zoom = 1.3 }.RecordedHeight % 2);

    [Fact]
    public void Reads_the_zoom_from_the_configuration_file()
    {
        using var folder = new TempFolder().Created();

        File.WriteAllText(Path.Combine(folder, ProjectRoot.MarkerFileName), """{ "capture": { "width": 1920, "height": 1080, "zoom": 1.5 } }""");

        Assert.Equal(1.5, ProjectConfig.Load(folder).Capture.Zoom);
    }
}

using Cueline.Artifacts;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>The project's <c>"capture"</c> and <c>"encoding"</c> read into the cut's options once, for every film and the what's-new film.</summary>
public sealed class CutEncodingOptionsTests
{
    /// <summary>Why: every setting the project writes reaches ffmpeg; one left behind silently encodes with the default.</summary>
    [Fact]
    public void Every_capture_and_encoding_setting_reaches_the_cut()
    {
        var config = new ProjectConfig
        {
            Capture = new CaptureEntry { Width = 1280, Height = 720 },
            Encoding = new EncodingEntry
            {
                Codec = "libx265",
                Preset = "fast",
                Crf = 23,
                Fps = 60,
                AudioBitrate = "128k",
                Args = ["-tune", "animation"],
            },
        };

        var options = Cut.EncodingOptions(config, "temp-folder");

        Assert.Equal(1280, options.Width);
        Assert.Equal(720, options.Height);
        Assert.Equal("libx265", options.VideoCodec);
        Assert.Equal("fast", options.Preset);
        Assert.Equal(23, options.Crf);
        Assert.Equal(60, options.Fps);
        Assert.Equal("128k", options.AudioBitrate);
        Assert.Equal(["-tune", "animation"], options.ExtraArgs);
        Assert.Equal("temp-folder", options.TemporaryDirectory);
    }

    /// <summary>Why: "preset": null and "crf": null mean "say nothing"; they must not come back as the defaults.</summary>
    [Fact]
    public void Settings_left_unsaid_stay_unsaid()
    {
        var config = new ProjectConfig { Encoding = new EncodingEntry { Preset = null, Crf = null } };

        var options = Cut.EncodingOptions(config, "temp-folder");

        Assert.Null(options.Preset);
        Assert.Null(options.Crf);
    }

    /// <summary>Why: a project that says nothing is cut exactly as the cut's own defaults would cut it.</summary>
    [Fact]
    public void A_project_that_says_nothing_is_cut_with_the_defaults()
    {
        var options = Cut.EncodingOptions(new ProjectConfig(), "temp-folder");
        var defaults = new Cueline.Render.CutOptions();

        Assert.Equal(
            (defaults.Width, defaults.Height, defaults.VideoCodec, defaults.Preset, defaults.Crf, defaults.Fps, defaults.AudioBitrate),
            (options.Width, options.Height, options.VideoCodec, options.Preset, options.Crf, options.Fps, options.AudioBitrate));
        Assert.Empty(options.ExtraArgs);
    }
}

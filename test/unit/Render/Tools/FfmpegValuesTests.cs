using System.Globalization;

using Cueline.Render;

namespace Cueline.Tests;

/// <summary>Numbers as they are written into ffmpeg's arguments.</summary>
public sealed class FfmpegValuesTests
{
    /// <summary>Why: with a Polish locale "2.5" would be written "2,5", which ffmpeg reads as two arguments.</summary>
    [Fact]
    public void Writes_and_reads_with_a_dot_whatever_the_culture()
    {
        var was = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pl-PL");

            Assert.Equal("2.5", FfmpegValues.Seconds(2500));
            Assert.Equal("0.333", FfmpegValues.Number(1 / 3.0));
            Assert.Equal("1000000", FfmpegValues.Number(1_000_000));
            Assert.Equal(2500, FfmpegValues.Ms(2.5));
            Assert.Equal(1235, FfmpegValues.Ms(1.2346));
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    /// <summary>Why: a looped still without -t never ends, and ffmpeg waits for every input to end.</summary>
    [Fact]
    public void A_still_always_has_a_length()
    {
        Assert.Equal(["-loop", "1", "-t", "1.5", "-i", "card.png"], FfmpegValues.Still("card.png", 1500));
        Assert.Equal(["-loop", "1", "-framerate", "30", "-t", "2", "-i", "inset.png"], FfmpegValues.Still("inset.png", 2000, 30));
    }
}

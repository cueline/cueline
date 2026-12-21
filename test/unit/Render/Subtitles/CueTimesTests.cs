using System.Globalization;

using Cueline.Render;

namespace Cueline.Tests;

/// <summary>The times on a subtitle cue, as the subtitle files and the joined film's subtitles write and read them.</summary>
public sealed class CueTimesTests
{
    /// <summary>Why: players read WebVTT times with a dot and SubRip times with a comma; either one wrong drops every cue.</summary>
    [Theory]
    [InlineData(0, "00:00:00.000", "00:00:00,000")]
    [InlineData(1, "00:00:00.001", "00:00:00,001")]
    [InlineData(61_500, "00:01:01.500", "00:01:01,500")]
    [InlineData(3_723_456, "01:02:03.456", "01:02:03,456")]
    public void Writes_both_formats(int ms, string vtt, string srt)
    {
        Assert.Equal(vtt, CueTimes.Vtt(ms));
        Assert.Equal(srt, CueTimes.Srt(ms));
    }

    /// <summary>Why: a machine set to a language with another decimal sign must write the same file as any other.</summary>
    [Fact]
    public void Writes_the_same_whatever_the_culture()
    {
        var was = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");

            Assert.Equal("00:00:01.250", CueTimes.Vtt(1250));
            Assert.Equal("00:00:01,250", CueTimes.Srt(1250));
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    /// <summary>Why: WebVTT lets a cue leave its hours out; both forms come from the films Cueline joins.</summary>
    [Theory]
    [InlineData("01:02:03.456", 3_723_456)]
    [InlineData("02:03.456", 123_456)]
    [InlineData("00:00:00.000", 0)]
    public void Reads_a_time_with_or_without_its_hours(string stamp, int expected)
    {
        Assert.True(CueTimes.TryReadVtt(stamp, out var ms));
        Assert.Equal(expected, ms);
    }

    /// <summary>Why: a SubRip time or a line of text is not a WebVTT time, and reading it as one moved cues.</summary>
    [Theory]
    [InlineData("00:00:01,000")]
    [InlineData("1.5")]
    [InlineData("")]
    [InlineData("hello")]
    public void Refuses_anything_else(string stamp)
    {
        Assert.False(CueTimes.TryReadVtt(stamp, out var ms));
        Assert.Equal(0, ms);
    }

    /// <summary>Why: the joined film reads back what each film's subtitles wrote; a round trip must lose nothing.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    [InlineData(5_999_999)]
    public void What_is_written_reads_back_the_same(int ms)
    {
        Assert.True(CueTimes.TryReadVtt(CueTimes.Vtt(ms), out var read));
        Assert.Equal(ms, read);
    }

    /// <summary>Why: chapters and scan reports show whole seconds, with hours only past an hour; ASS subtitles take centiseconds.</summary>
    [Theory]
    [InlineData(0, false, "00:00", "0:00:00.00")]
    [InlineData(61_999, false, "01:01", "0:01:01.99")]
    [InlineData(3_723_456, true, "1:02:03", "1:02:03.45")]
    [InlineData(-5, false, "00:00", "0:00:00.00")]
    public void Writes_a_clock_and_ass_times(int ms, bool hours, string clock, string ass)
    {
        Assert.Equal(clock, CueTimes.Clock(ms, hours));
        Assert.Equal(ass, CueTimes.Ass(ms));
    }
}

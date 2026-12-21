using Cueline.Render;

namespace Cueline.Tests;

public sealed class SubtitlesTests
{
    [Fact]
    public void Writes_one_cue_per_paragraph_where_it_is_spoken()
    {
        var text = Subtitles.ToText(Plan(
            new PlacedClip(1, "voice/en/1-0.wav", 0, 1840, "Open the customer list."),
            new PlacedClip(2, "voice/en/2-0.wav", 2240, 1120, "Click Add.")));

        Assert.Equal(
            """
            WEBVTT

            00:00:00.000 --> 00:00:01.840
            Open the customer list.

            00:00:02.240 --> 00:00:03.360
            Click Add.

            """.ReplaceLineEndings("\n"),
            text);
    }

    /// <summary>A step that was named but never narrated has nothing to show on screen.</summary>
    [Fact]
    public void Leaves_out_a_clip_with_nothing_said()
        => Assert.Equal("WEBVTT\n", Subtitles.ToText(Plan(new PlacedClip(1, "a.wav", 0, 500, "  "))));

    /// <summary>
    /// Read with a Polish or German locale, a comma would land where WebVTT expects a dot and every
    /// player would refuse the file.
    /// </summary>
    [Fact]
    public void Writes_times_the_way_the_format_wants_them_whatever_the_machine_thinks()
    {
        var text = Subtitles.ToText(Plan(new PlacedClip(1, "a.wav", 3_723_456, 500, "Late.")));

        Assert.Contains("01:02:03.456", text);
        Assert.DoesNotContain(',', text);
    }

    private static FilmPlan Plan(params PlacedClip[] clips)
        => new([new FilmSegment(0, 0, 10_000)], clips, [], 10_000);
}

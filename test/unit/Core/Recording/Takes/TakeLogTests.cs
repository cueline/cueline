namespace Cueline.Tests;

/// <summary>The takes and the clock a session keeps, the same for every engine.</summary>
public sealed class TakeLogTests
{
    [Fact]
    public void Writes_each_take_down_with_its_clapperboard_and_forgets_it_for_the_next()
    {
        var log = new TakeLog();

        log.Begin();
        log.SlateEndedAtMs = 40;
        log.Close("take-0.mkv", 900);

        log.Begin();
        log.Close(null, 1500);

        Assert.Equal([0, 1], log.Takes.Select(t => t.Index));
        Assert.Equal(TimeSpan.FromMilliseconds(40), log.Takes[0].SlateEndedAt);
        Assert.Null(log.Takes[1].SlateEndedAt);
        Assert.Null(log.LastVideo);
    }

    [Fact]
    public void Measures_a_story_from_when_the_session_began()
    {
        var log = new TakeLog();

        Assert.Equal(log.StartedAt, log.Stamped(null).RecordingStartedAt);
        Assert.True(log.Stamped(new PlayOptions { CaptureInsets = true }).CaptureInsets);
    }
}

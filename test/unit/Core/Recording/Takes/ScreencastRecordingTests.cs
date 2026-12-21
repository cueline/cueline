namespace Cueline.Tests;

/// <summary>
/// What the browser and ffmpeg are asked when a browser take is recorded. Both decide how sharp the
/// film can ever be, and neither can be read back from a finished file.
/// </summary>
public sealed class ScreencastRecordingTests
{
    /// <summary>
    /// Why: films showed banding and blocking on boards. The frames are asked for at the top of the
    /// JPEG scale and no larger than the page — a frame shrunk by the browser is text gone soft.
    /// </summary>
    [Fact]
    public void Asks_the_browser_for_full_quality_frames_the_size_of_the_page()
    {
        var asked = ScreencastRecording.StartParameters(1280, 720);

        Assert.Equal("jpeg", asked["format"]);
        Assert.Equal(100, asked["quality"]);
        Assert.Equal(1280, asked["maxWidth"]);
        Assert.Equal(720, asked["maxHeight"]);
    }

    /// <summary>
    /// The recording is raw material, encoded once more by the cut: lossless, full colour, at exactly
    /// the picture's size, in a container a test that dies mid-take still leaves readable.
    /// </summary>
    [Fact]
    public void Writes_the_take_losslessly_at_the_pictures_size()
    {
        var said = string.Join(' ', ScreencastRecording.Arguments("take-0.mkv", 1280, 720, ScreencastRecording.DefaultFps));

        Assert.Contains("-f image2pipe -c:v mjpeg -framerate 30 -i -", said);
        Assert.Contains("scale=1280:720", said);
        Assert.Contains("-c:v libx264 -preset ultrafast -crf 0 -pix_fmt yuv444p take-0.mkv", said);
    }

    /// <summary>
    /// Why: films stuttered five times a second — takes were written at a fixed 25 frames a second
    /// and cut at 30, so the cut repeated every sixth frame. A take is written at the film's own rate.
    /// </summary>
    [Theory]
    [InlineData(30)]
    [InlineData(25)]
    [InlineData(60)]
    public void Writes_the_take_at_the_films_frame_rate(int fps)
    {
        var said = string.Join(' ', ScreencastRecording.Arguments("take-0.mkv", 1280, 720, fps));

        Assert.Contains($"-framerate {fps} -i -", said);
    }

    /// <summary>
    /// Why: the default the recorder falls back on is the default of "encoding.fps", so a take
    /// recorded without a project still needs nothing repeated by the cut.
    /// </summary>
    [Fact]
    public void Falls_back_on_the_default_film_rate()
        => Assert.Equal(ScreencastRecording.DefaultFps, new Cueline.Artifacts.EncodingEntry().Fps);

    [Fact]
    public void An_ffmpeg_that_is_not_there_cannot_start()
        => Assert.False(ScreencastRecording.CanStart(Path.Combine(Path.GetTempPath(), "cueline-tests", "no-such-ffmpeg")));

    [Fact]
    public void A_program_that_refuses_the_question_is_no_ffmpeg()
        => Assert.False(ScreencastRecording.CanStart("dotnet"));

    /// <summary>
    /// Why: the check runs before every browser take. A program that never answers must not hold the
    /// take up for ever: it is killed and counts as one that cannot start.
    /// </summary>
    [Fact]
    public void A_program_that_does_not_answer_in_time_is_killed()
        => Assert.False(ScreencastRecording.CanStart("dotnet", TimeSpan.Zero));

    /// <summary>
    /// Why: ffmpeg is already running when the frames are hooked up. A hook that fails must not leave
    /// it running with its input open.
    /// </summary>
    [Fact]
    public async Task A_failure_to_hear_frames_stops_ffmpeg_and_is_thrown()
    {
        var ffmpeg = RequireFfmpeg();
        var folder = Folder();
        var sent = new List<string>();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => ScreencastRecording.StartAsync(
            (command, _) => { sent.Add(command); return Task.CompletedTask; },
            _ => false,
            _ => throw new InvalidOperationException("no events"),
            ffmpeg, folder, "take-0.mkv", 64, 48, ScreencastRecording.DefaultFps, "a test"));

        Assert.Equal("no events", thrown.Message);
        Assert.Empty(sent);
    }

    /// <summary>
    /// Why: a framework's teardown and a failing take may both finish the recording at once. It is
    /// finished once: the screencast stopped once, ffmpeg's input closed once.
    /// </summary>
    [Fact]
    public async Task Finishing_twice_at_once_finishes_once()
    {
        var ffmpeg = RequireFfmpeg();
        var stops = 0;
        var detached = 0;

        var recording = await ScreencastRecording.StartAsync(
            async (command, _) =>
            {
                if (command == "Page.stopScreencast")
                {
                    Interlocked.Increment(ref stops);
                    await Task.Delay(50);
                }
            },
            _ => false,
            _ => () => Interlocked.Increment(ref detached),
            ffmpeg, Folder(), "take-0.mkv", 64, 48, ScreencastRecording.DefaultFps, "a test");

        var finishing = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            try
            {
                await recording.DisposeAsync();
            }
            catch (CuelineException)
            {
                // No frame was sent, so ffmpeg has nothing to write; only how often it was finished counts.
            }
        }));

        await Task.WhenAll(finishing);

        Assert.Equal(1, stops);
        Assert.Equal(1, detached);
    }

    private static string RequireFfmpeg()
    {
        Assert.SkipUnless(ScreencastRecording.CanStart("ffmpeg"), "ffmpeg is not on this machine.");

        return "ffmpeg";
    }

    private static string Folder() => Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));
}

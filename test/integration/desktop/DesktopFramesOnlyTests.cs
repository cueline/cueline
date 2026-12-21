using System.IO;

using Cueline.Artifacts;

using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>
/// <c>cueline render --frames-only</c> on a desktop: each step photographed for the guide, into the
/// same files a browser run writes. Opens the test window in a corner for a few seconds and never
/// moves the pointer.
/// </summary>
[Trait("Category", "Desktop")]
public sealed class DesktopFramesOnlyTests
{
    /// <summary>
    /// Why: the guide is built from stills/ and stills.json whichever driver played the story, so a
    /// desktop still has the browser's names and the picture's size, and the control the step touched
    /// is cut out beside it.
    /// </summary>
    [Fact]
    public async Task Photographs_a_step_and_its_control_into_the_browser_s_files()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var frames = TestApplication.Folder();
        var session = await TestApplication.PhotographedAsync(frames);

        try
        {
            Assert.True(session.Photographing);
            Assert.False(session.Filming);

            var still = await session.TakeStillAsync(3, [new Mark(20, 20, 60, 20)]);

            Assert.Equal(StillsFile.ScreenFileFor(3), still.File);
            Assert.Equal(StillsFile.ControlFileFor(3), still.Control);
            Assert.Equal((TestApplication.Width, TestApplication.Height), TestApplication.SizeOf(Path.Combine(frames, still.File)));

            var (width, height) = TestApplication.SizeOf(Path.Combine(frames, still.Control!));
            Assert.InRange(width, 60, TestApplication.Width);
            Assert.InRange(height, 20, TestApplication.Height);
        }
        finally
        {
            await session.DisposeAsync();

            if (Directory.Exists(frames))
                Directory.Delete(frames, recursive: true);
        }
    }

    /// <summary>
    /// Why: a step that touched nothing has no control to cut out, as in a browser — the still alone.
    /// </summary>
    [Fact]
    public async Task A_step_that_touched_nothing_has_the_picture_alone()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var frames = TestApplication.Folder();
        var session = await TestApplication.PhotographedAsync(frames);

        try
        {
            var still = await session.TakeStillAsync(1, []);

            Assert.Null(still.Control);
            Assert.True(File.Exists(Path.Combine(frames, still.File)));
        }
        finally
        {
            await session.DisposeAsync();

            if (Directory.Exists(frames))
                Directory.Delete(frames, recursive: true);
        }
    }

    /// <summary>
    /// Why: a session that was not asked for stills has nowhere to put one, and says so rather than
    /// writing pictures somewhere nobody looks.
    /// </summary>
    [Fact]
    public async Task A_run_that_takes_no_stills_says_so()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var session = await TestApplication.PhotographedAsync(frames: null);

        try
        {
            Assert.False(session.Photographing);
            await Assert.ThrowsAsync<CuelineException>(() => session.TakeStillAsync(1, []));
        }
        finally
        {
            await session.DisposeAsync();
        }
    }
}

/// <summary>What a frames-only desktop run is set up with, checked without a desktop.</summary>
public sealed class DesktopFramesOnlySettings
{
    /// <summary>
    /// Why: a frames-only run is for refreshing the guide quickly; like the browser packages it moves
    /// at setting-up speed, with the pointer jumping rather than travelling.
    /// </summary>
    [Fact]
    public void Moves_at_the_browser_packages_frames_only_pace()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(1), StoryRunCore.FramesTempo.CursorTravel);
        Assert.Equal(Tempo.Fast.TypingDelay, StoryRunCore.FramesTempo.TypingDelay);
    }
}

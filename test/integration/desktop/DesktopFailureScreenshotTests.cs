using System.IO;

using Xunit;

namespace Cueline.Desktop.Tests;

/// <summary>
/// The picture beside <c>failure.json</c> on the real desktop: taken of the application with its
/// covers on, and never when anything else could be in it. Opens the test window in a corner for a few
/// seconds and never moves the pointer.
/// </summary>
[Trait("Category", "Desktop")]
public sealed class DesktopFailureScreenshotTests
{
    /// <summary>
    /// Why: an agent reading failure.json needs to see where the story stopped, and the picture is of
    /// the recorded rectangle only — the application, at the picture's size — not of the desktop.
    /// </summary>
    [Fact]
    public async Task Photographs_the_picture_where_the_application_is()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var folder = TestApplication.Folder();
        var file = Path.Combine(folder, "failure.png");

        Directory.CreateDirectory(folder);

        var session = await TestApplication.PhotographedAsync(folder);

        try
        {
            Assert.True(await session.TryPhotographAsync(file));
            Assert.Equal((TestApplication.Width, TestApplication.Height), TestApplication.SizeOf(file));
        }
        finally
        {
            await session.DisposeAsync();
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// Why: a run with no covers running could photograph something a story meant to cover; the desktop
    /// is the user's, so such a run takes no picture at all.
    /// </summary>
    [Fact]
    public async Task Takes_no_picture_on_a_run_with_no_covers()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var folder = TestApplication.Folder();
        var file = Path.Combine(folder, "failure.png");

        Directory.CreateDirectory(folder);

        // Nobody films and nobody photographs, and this test process is no run the command line asked
        // for: nothing is covered, so nothing may be photographed.
        var session = await TestApplication.PhotographedAsync(frames: null);

        try
        {
            Assert.False(await session.TryPhotographAsync(file));
            Assert.False(File.Exists(file));
        }
        finally
        {
            await session.DisposeAsync();
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// Why: a window of another program over the application — a chat, a mail — is somebody's private
    /// business, and a failure picture must never carry it, whatever the frame guard is set to.
    /// </summary>
    [Fact]
    public async Task Takes_no_picture_when_another_program_s_window_is_over_it()
    {
        TestApplication.SkipUnlessTheDesktopIsFree();

        var folder = TestApplication.Folder();
        var file = Path.Combine(folder, "failure.png");

        Directory.CreateDirectory(folder);

        var session = await TestApplication.PhotographedAsync(folder);

        try
        {
            using (new TestApplication.Intruder(TestApplication.Left + 100, TestApplication.Top + 80, 240, 150))
            {
                await Task.Delay(300, TestContext.Current.CancellationToken);

                Assert.False(await session.TryPhotographAsync(file));
            }

            Assert.False(File.Exists(file));
        }
        finally
        {
            await session.DisposeAsync();
            Directory.Delete(folder, recursive: true);
        }
    }
}

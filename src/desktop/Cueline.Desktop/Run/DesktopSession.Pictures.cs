using System.IO;
using System.Windows.Automation;

namespace Cueline.Desktop;

public partial class DesktopSession
{
    /// <summary>
    /// Photographs a step for the written guide — the whole picture, and the control the step touched
    /// on its own, cut from the same picture. What <see cref="PlayOptions.TakeStill"/> is on a
    /// frames-only run. Covers, light and click ring are in it: they are layered windows over the
    /// picture, and the photograph takes those in.
    /// </summary>
    /// <param name="step">The step's number.</param>
    /// <param name="marks">The boxes the step touched, in the picture's own pixels.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public Task<StepStill> TakeStillAsync(int step, IReadOnlyList<Mark> marks, CancellationToken cancellationToken = default)
    {
        var scene = _stage ?? throw new CuelineException("The application is not open.");

        // A window the frame guard stopped the run for may be in the picture: none is taken.
        scene.ThrowIfInterrupted();

        var (width, height) = Size;
        var picture = ScreenPicture.Take(scene.Origin.X, scene.Origin.Y, width, height);

        return StepStills.TakeAsync(
            _options.FramesFolder,
            nameof(DesktopOptions),
            step,
            marks,
            (width, height),
            path => File.WriteAllBytesAsync(path, ScreenPicture.Png(picture), cancellationToken),
            async (path, crop) =>
            {
                await File.WriteAllBytesAsync(path, ScreenPicture.Png(picture, crop), cancellationToken);

                return true;
            });
    }

    /// <summary>
    /// Photographs the picture where a step failed, into <paramref name="file"/>, and says whether it
    /// did. Nothing is photographed unless it can only show the application with its covers on: a run
    /// with no covers running (a plain test run), an application window no longer filling the picture,
    /// or any window of another program over it — whatever the frame guard is set to — means no picture.
    /// The desktop is the user's, and what else is on it is not the story's to photograph.
    /// </summary>
    internal async Task<bool> TryPhotographAsync(string file)
    {
        if (_stage is not { Redactor: { } redactor } scene)
            return false;

        // What the failed step drew last is covered too.
        await redactor.RefreshAsync();

        var (width, height) = Size;
        var origin = scene.Origin;

        if (!Fills(scene.Window, origin, width, height) || Intruded(scene.Window, origin, width, height))
            return false;

        var png = ScreenPicture.Png(origin.X, origin.Y, width, height);

        await File.WriteAllBytesAsync(file, png);

        return true;
    }

    /// <summary>Whether the application's window still covers the whole picture — it overhangs it when it is in place.</summary>
    private static bool Fills(AutomationElement window, (int X, int Y) origin, int width, int height)
    {
        try
        {
            var box = window.Current.BoundingRectangle;

            return !box.IsEmpty
                && box.X <= origin.X && box.Y <= origin.Y
                && box.X + box.Width >= origin.X + width && box.Y + box.Height >= origin.Y + height;
        }
        catch (ElementNotAvailableException)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether a window of another program is over the picture now, by one look of the frame guard's
    /// rules — taken whether or not the guard is watching this run.
    /// </summary>
    private bool Intruded(AutomationElement window, (int X, int Y) origin, int width, int height)
    {
        try
        {
            // Off camera counts too: the picture is of now, whatever the film would cut.
            var look = GuardOver(window, origin, width, height, FrameGuardMode.Warn, _log.Takes.Count, _log.TakeStartedAtMs, () => false);

            return look.Check().Count > 0;
        }
        catch (ElementNotAvailableException)
        {
            return true;
        }
    }
}

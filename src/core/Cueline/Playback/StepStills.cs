using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// A step's still for the written guide, taken the same way by every engine: the whole picture into
/// <c>stills/</c>, and the control the step touched on its own beside it when the marks frame one.
/// </summary>
internal static class StepStills
{
    /// <summary>Photographs one step and names the files it wrote.</summary>
    /// <param name="framesFolder">Where the run writes its stills, or <c>null</c> on a run that takes none.</param>
    /// <param name="options">The engine's options type, for the message when there is no folder.</param>
    /// <param name="step">The step's number.</param>
    /// <param name="marks">The boxes the step touched, in the picture's own pixels.</param>
    /// <param name="size">The picture's size, or <c>null</c> when no control can be cut from it.</param>
    /// <param name="shootScreen">Writes the whole picture to the path it is given.</param>
    /// <param name="shootControl">Writes the crop to the path it is given and says whether it could.</param>
    public static async Task<StepStill> TakeAsync(
        string? framesFolder,
        string options,
        int step,
        IReadOnlyList<Mark> marks,
        (int Width, int Height)? size,
        Func<string, Task> shootScreen,
        Func<string, Mark, Task<bool>> shootControl)
    {
        ArgumentNullException.ThrowIfNull(marks);

        var run = framesFolder ?? throw new CuelineException($"This run takes no stills: its {options} name no FramesFolder.");
        var screen = StillsFile.ScreenFileFor(step);

        Directory.CreateDirectory(Path.Combine(run, StillsFile.Folder));

        await shootScreen(StillsFile.PathIn(run, screen));

        if (size is not var (width, height) || ControlCrop.For(marks, width, height) is not { } crop)
            return new StepStill(screen);

        var control = StillsFile.ControlFileFor(step);

        return await shootControl(StillsFile.PathIn(run, control), crop)
            ? new StepStill(screen, control)
            : new StepStill(screen);
    }
}

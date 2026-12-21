using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// Stands in for the stage until the application is open, and forwards to it afterwards.
/// <para>
/// A story is read before anything runs — by <c>cueline render</c>, in a process that does not even
/// carry the Windows desktop libraries. Desktop objects built while it is read are handed this, and
/// it holds nothing of UI Automation itself; the window is looked up only when an action runs.
/// </para>
/// </summary>
internal sealed class DesktopUnderstudy(Func<IDesktopStage> stage)
    : SceneUnderstudy<IDesktopStage>(stage), IDesktopStage, IDesktopLight, IDesktopPicture
{
    /// <inheritdoc />
    public AutomationElement Window => Real.Window;

    /// <inheritdoc />
    public (int X, int Y) Origin => Real.Origin;

    /// <inheritdoc />
    public (int Width, int Height) Size => (Real as IDesktopPicture)?.Size
        ?? throw new CuelineException("This desktop stage does not say how large its picture is.");

    /// <inheritdoc />
    public Task ReleaseLookAsync(CancellationToken cancellationToken = default) => Real.ReleaseLookAsync(cancellationToken);

    /// <inheritdoc />
    public void Light(TargetBox box) => (Real as IDesktopLight)?.Light(box);

    /// <inheritdoc />
    public void ThrowIfInterrupted() => (Real as IDesktopLight)?.ThrowIfInterrupted();
}

namespace Cueline.Desktop;

/// <summary>
/// What a desktop control's camera target asks of the stage beyond <see cref="IDesktopStage"/>: to be
/// lit, and whether the recording is still going. Internal, so <see cref="IDesktopStage"/> stays what
/// anybody can implement.
/// </summary>
internal interface IDesktopLight
{
    /// <summary>Lights this box of the picture, in the picture's own pixels — when anybody is filming.</summary>
    void Light(TargetBox box);

    /// <summary>Throws the reason the recording was stopped, if it was.</summary>
    void ThrowIfInterrupted();
}

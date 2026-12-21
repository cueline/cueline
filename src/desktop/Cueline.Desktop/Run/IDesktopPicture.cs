namespace Cueline.Desktop;

/// <summary>
/// How large the recorded picture is — what a photograph of a control is kept inside. Internal, like
/// <see cref="IDesktopLight"/>, so <see cref="IDesktopStage"/> stays what anybody can implement.
/// </summary>
internal interface IDesktopPicture
{
    /// <summary>The picture's size in physical pixels, from <see cref="IDesktopStage.Origin"/>.</summary>
    (int Width, int Height) Size { get; }
}

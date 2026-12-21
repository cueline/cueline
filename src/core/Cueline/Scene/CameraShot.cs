namespace Cueline;

/// <summary>
/// One target on one camera — what <c>locator.OnCamera(camera)</c> returns, so the action reads
/// where it is written: <c>locator.OnCamera(camera).ClickAsync()</c>.
/// </summary>
/// <param name="Camera">The camera filming it.</param>
/// <param name="Target">What is filmed.</param>
public readonly record struct CameraShot(ICamera Camera, ICameraTarget Target)
{
    /// <inheritdoc cref="ICamera.ClickAsync"/>
    public Task ClickAsync(CancellationToken cancellationToken = default) => Required.ClickAsync(Target, cancellationToken);

    /// <inheritdoc cref="ICamera.PointAtAsync"/>
    public Task PointAtAsync(CancellationToken cancellationToken = default) => Required.PointAtAsync(Target, cancellationToken);

    /// <inheritdoc cref="ICamera.TypeAsync"/>
    public Task TypeAsync(string text, CancellationToken cancellationToken = default) => Required.TypeAsync(Target, text, cancellationToken);

    /// <inheritdoc cref="ICamera.FillAsync"/>
    public Task FillAsync(string text, CancellationToken cancellationToken = default) => Required.FillAsync(Target, text, cancellationToken);

    /// <inheritdoc cref="ICamera.MarkAsync"/>
    public Task MarkAsync(CancellationToken cancellationToken = default) => Required.MarkAsync(Target, cancellationToken);

    /// <inheritdoc cref="ICamera.LightAsync"/>
    public Task LightAsync(CancellationToken cancellationToken = default) => Required.LightAsync(Target, cancellationToken);

    /// <summary>
    /// The camera, or a plain explanation: a <c>default</c> shot — a field nobody assigned — has
    /// none, and would otherwise fail with a null reference nobody can place.
    /// </summary>
    private ICamera Required => Camera ?? throw new CuelineException(
        "This shot has no camera. Make it with OnCamera(camera), passing the test's Camera or the one a page object was given.");
}

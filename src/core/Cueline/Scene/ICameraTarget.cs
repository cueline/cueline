namespace Cueline;

/// <summary>
/// One element, as far as the <see cref="Camera"/> needs to know: how to reach it, measure it,
/// light it, and act on it with the real pointer and keyboard.
/// <para>
/// The camera decides the order — wait, frame, write the box down, light, travel, press — and that
/// order is the same on every platform. A target supplies only what differs: a browser element
/// waits for Playwright's actionability checks and is clicked by Playwright's mouse; a desktop
/// control is clicked by the pointer the drawn cursor already is, so its pointer methods do nothing.
/// </para>
/// <para>
/// Every method is handed the scene the camera films, and a target takes the pointer, the look and
/// the tempo from it on every call rather than holding them. The element itself is the target's own
/// — a Playwright locator, a UI Automation element — and belongs to the page or window it was found
/// on, so make a target when the action runs, not before a new take. A target that needs more than
/// <see cref="IScene"/> — a browser target needs the page — says so with a
/// <see cref="CuelineException"/> when it is handed the wrong kind of scene.
/// </para>
/// <para>
/// Cueline provides the targets for Playwright locators and UI Automation elements. Another driver
/// (Selenium, say) implements this interface for its own elements, and usually its own
/// <see cref="IScene"/> too — the drawn cursor and the light live in the page it drives — and is
/// then filmed by the same camera, in the same order.
/// </para>
/// </summary>
public interface ICameraTarget
{
    /// <summary>
    /// Waits until a click would land on the target and do something — on screen, still, enabled and
    /// not covered. Asked only before a click. Nothing, where the platform cannot tell.
    /// </summary>
    /// <param name="scene">The scene the camera films.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ReadyForClickAsync(IScene scene, CancellationToken cancellationToken = default);

    /// <summary>
    /// Brings the target into view — gracefully when somebody is watching — and measures it, in the
    /// recorded picture's own pixels. Throws when it has no box to send the cursor to.
    /// </summary>
    /// <param name="scene">The scene the camera films.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task<TargetBox> FrameAsync(IScene scene, CancellationToken cancellationToken = default);

    /// <summary>Lights the target for the viewer. Nothing, where the platform has no light.</summary>
    /// <param name="scene">The scene the camera films.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task LightAsync(IScene scene, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves the real pointer to a point, at the same time as the drawn cursor travels there.
    /// Nothing, where the drawn cursor is the real pointer.
    /// </summary>
    /// <param name="scene">The scene the camera films.</param>
    /// <param name="x">Where, from the left of the picture, in its own pixels.</param>
    /// <param name="y">Where, from the top of the picture, in its own pixels.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task MovePointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clicks with the real pointer at a point, between the drawn cursor's press and release.
    /// Nothing, where the drawn cursor's press is itself the real click.
    /// </summary>
    /// <param name="scene">The scene the camera films.</param>
    /// <param name="x">Where, from the left of the picture, in its own pixels.</param>
    /// <param name="y">Where, from the top of the picture, in its own pixels.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ClickPointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default);

    /// <summary>Empties the target, already clicked, without typing anything.</summary>
    /// <param name="scene">The scene the camera films.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ClearAsync(IScene scene, CancellationToken cancellationToken = default);

    /// <summary>
    /// Types into the target, already clicked, one character at a time at the pace of
    /// <see cref="Tempo.TypingDelay"/>.
    /// </summary>
    /// <param name="scene">The scene the camera films.</param>
    /// <param name="text">The text to type.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task TypeAsync(IScene scene, string text, CancellationToken cancellationToken = default);
}

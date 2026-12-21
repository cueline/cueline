using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// A Playwright locator, as the <see cref="Camera"/> films it.
/// <para>
/// Everything browser-specific about putting an action on camera lives here, and nowhere else:
/// waiting for Playwright's actionability checks, bringing the element into view before it is
/// measured, lighting it, and moving and clicking Playwright's mouse. <see cref="PlaywrightPageObject"/>,
/// a page object that takes an <see cref="ICamera"/>, and <c>locator.OnCamera(camera)</c> all end up
/// here — which is what makes their films the same.
/// </para>
/// </summary>
internal sealed class LocatorTarget : ICameraTarget
{
    private readonly ILocator _locator;

    public LocatorTarget(ILocator locator) => _locator = locator ?? throw new ArgumentNullException(nameof(locator));

    /// <summary>
    /// Asks Playwright for a trial click, which checks that the element is visible, still, enabled
    /// and not covered by anything — and clicks nothing. The click itself lands on a point on the
    /// screen, and a point does not wait: an application that puts up a "please wait" layer after
    /// every navigation would take the click on that layer, and the step would end with nothing
    /// having happened.
    /// </summary>
    public Task ReadyForClickAsync(IScene scene, CancellationToken cancellationToken = default) => _locator.ClickAsync(new() { Trial = true });

    /// <summary>
    /// The middle of something that is on screen by the time it is measured.
    /// <para>
    /// The order here is the whole point. Playwright calls an element "visible" as soon as it has
    /// a box, whether or not that box is anywhere near the viewport — so a button below the fold is
    /// visible, has a bounding box with a y of three thousand, and a click sent to that coordinate
    /// <b>lands on nothing and raises nothing</b>. The run then fails several steps later, on
    /// something unrelated. So the page is brought to the element first and measured afterwards.
    /// </para>
    /// <para>
    /// Two calls bring it there rather than a choice between them. The first travels the page over
    /// time, and does nothing at all on a run with no audience. The second is correctness and runs
    /// always: it is Playwright's own, it costs nothing when the element is already in view, and it
    /// is what guarantees the coordinate a click is about to be sent to is a coordinate the browser
    /// can hit. A sticky header sitting over the element is the case that needs both.
    /// </para>
    /// </summary>
    public async Task<TargetBox> FrameAsync(IScene scene, CancellationToken cancellationToken = default)
    {
        var stage = StageOf(scene);

        await _locator.WaitForAsync(new() { State = WaitForSelectorState.Visible });

        await stage.Look.ScrollToAsync(_locator, stage.Tempo.ScrollDuration, cancellationToken);
        await _locator.ScrollIntoViewIfNeededAsync();

        var box = await _locator.BoundingBoxAsync()
            ?? throw new CuelineException(
                "This element is visible but has no box on screen, so there is nowhere to send the " +
                "cursor. An element with no size usually means the locator matched a wrapper rather " +
                "than the thing inside it.");

        // The middle worked out in single precision, as Playwright measures — see TargetBox.Centre.
        return new TargetBox(box.X, box.Y, box.Width, box.Height)
        {
            Centre = (box.X + (box.Width / 2), box.Y + (box.Height / 2)),
        };
    }

    /// <inheritdoc />
    public Task LightAsync(IScene scene, CancellationToken cancellationToken = default) => StageOf(scene).Look.LightAsync(_locator, cancellationToken);

    /// <summary>
    /// Playwright's mouse — the only pointer the page can react to — in steps, so the page sees
    /// a hover on the way rather than a jump.
    /// </summary>
    public Task MovePointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default)
    {
        var stage = StageOf(scene);

        return stage.Page.Mouse.MoveAsync((float)x, (float)y, new() { Steps = stage.Tempo.CursorSteps });
    }

    /// <inheritdoc />
    public Task ClickPointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default)
        => StageOf(scene).Page.Mouse.ClickAsync((float)x, (float)y);

    /// <inheritdoc />
    public Task ClearAsync(IScene scene, CancellationToken cancellationToken = default) => _locator.ClearAsync();

    /// <summary>
    /// One character at a time. Playwright's <c>FillAsync</c> puts the whole value in at once, which on
    /// camera looks exactly like a paste from the clipboard.
    /// </summary>
    public Task TypeAsync(IScene scene, string text, CancellationToken cancellationToken = default)
        => _locator.PressSequentiallyAsync(text, new() { Delay = (float)StageOf(scene).Tempo.TypingDelay.TotalMilliseconds });

    /// <summary>
    /// The browser stage behind the scene. A locator lives on a page, and only a browser stage has
    /// one — a desktop camera handed a locator is a mistake worth naming.
    /// </summary>
    private static IPlaywrightStage StageOf(IScene scene) => scene.As<IPlaywrightStage>(
        "A browser element can only be filmed by the camera of a browser stage.",
        "Use the Camera of the test or page object that plays in the browser.");
}

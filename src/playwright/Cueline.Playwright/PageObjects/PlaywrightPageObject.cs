using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// A screen, named in the words the product uses. A story says "add a customer"; it never says
/// "find the element matching this selector".
/// <para>
/// Cueline leans on this harder than a test framework needs to, for a reason that only shows up
/// once there is narration: a line of commentary sits directly beside the call it describes. When
/// "Click Add above the list" does not read like <c>Customers.AddAsync()</c>, one of the two is
/// lying — and page objects are what let you put them side by side and notice.
/// </para>
/// <para>
/// The helpers below all bring the page to what they are about to touch, move the visible cursor
/// there and light it before they act — because an action the viewer cannot see anything perform
/// reads as the screen changing on its own, and one they cannot find on screen reads as nothing at
/// all.
/// </para>
/// <para>
/// <b>Inheriting is a convenience, not a requirement.</b> The helpers are a thin layer over the
/// stage's <see cref="ICamera"/>. A page object that already has a base class of its own takes an
/// <see cref="ICamera"/> in its constructor and calls it, and a single line of Playwright goes on
/// camera with <c>locator.OnCamera(camera)</c>; all three produce the same film.
/// </para>
/// </summary>
public abstract class PlaywrightPageObject
{
    /// <inheritdoc cref="PlaywrightPageObject"/>
    protected PlaywrightPageObject(IPlaywrightStage stage) => Stage = stage ?? throw new ArgumentNullException(nameof(stage));

    /// <summary>Where this screen is being played out.</summary>
    protected IPlaywrightStage Stage { get; }

    /// <summary>
    /// The page as it is right now. Always asked for fresh — see <see cref="IPlaywrightStage"/> for what
    /// holding onto it would cost.
    /// </summary>
    protected IPage Page => Stage.Page;

    /// <summary>
    /// Clicks, with the cursor travelling there first and a ring where it lands.
    /// <para>
    /// First it waits until the thing can actually take the click — visible, still, enabled and not
    /// covered by anything — by asking Playwright for a trial click, which checks all of that and
    /// clicks nothing. The click itself lands on a point on the screen, and a point does not wait:
    /// an application that puts up a "please wait" layer after every navigation would take the
    /// click on that layer, and the step would end with nothing having happened.
    /// </para>
    /// <para>
    /// The stage's <see cref="ICamera"/> does the work, exactly as it does for a page object that
    /// takes a camera instead of inheriting this class, and for <c>locator.OnCamera(camera)</c>.
    /// </para>
    /// </summary>
    protected Task ClickAsync(ILocator locator, CancellationToken cancellationToken = default) => Stage.Camera.ClickAsync(locator, cancellationToken);

    /// <summary>
    /// Types, one character at a time.
    /// <para>
    /// This is the only way Cueline fills a field. Playwright's <c>FillAsync</c> puts the whole
    /// value in at once, which on camera looks exactly like a paste from the clipboard and teaches
    /// the viewer nothing about where they are meant to type.
    /// </para>
    /// </summary>
    protected Task TypeAsync(ILocator locator, string text, CancellationToken cancellationToken = default) => Stage.Camera.TypeAsync(locator, text, cancellationToken);

    /// <summary>
    /// Takes the cursor to something and leaves it there, without clicking.
    /// <para>
    /// The "look at this" gesture: the narrator is talking about a button and the viewer needs to
    /// know which one. Clicking would do something else entirely, and saying it without pointing
    /// leaves them hunting across the screen.
    /// </para>
    /// </summary>
    protected Task PointAtAsync(ILocator locator, CancellationToken cancellationToken = default) => Stage.Camera.PointAtAsync(locator, cancellationToken);

    /// <summary>
    /// Lights something without travelling the cursor there or clicking it — what a step's
    /// <c>.At("save", () =&gt; Editor.LightSaveAsync())</c> calls, so the element lights up on the word
    /// the narrator says about it. See <see cref="ICamera.LightAsync"/>.
    /// </summary>
    protected Task LightAsync(ILocator locator, CancellationToken cancellationToken = default) => Stage.Camera.LightAsync(locator, cancellationToken);

    /// <summary>Waits until something is on screen.</summary>
    protected Task ExpectVisibleAsync(ILocator locator, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(locator);
        cancellationToken.ThrowIfCancellationRequested();

        return locator.WaitForAsync(new() { State = WaitForSelectorState.Visible });
    }

    /// <summary>
    /// Waits until something is gone. Covers both ways of being gone — hidden by a style, and
    /// simply not rendered — because from the viewer's side they are the same thing.
    /// </summary>
    protected Task ExpectHiddenAsync(ILocator locator, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(locator);
        cancellationToken.ThrowIfCancellationRequested();

        return locator.WaitForAsync(new() { State = WaitForSelectorState.Hidden });
    }
}

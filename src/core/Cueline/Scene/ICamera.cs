namespace Cueline;

/// <summary>
/// Everything a story does for the viewer around an action: the page brought to what is about to be
/// touched, the drawn cursor travelling there, the target lit, the ring a click leaves — and the box
/// it touched written down, which is what frames a close-up, places an inset and illustrates the
/// guide.
/// <para>
/// <b>One camera, three ways to hold it.</b> A page object that inherits <c>PlaywrightPageObject</c> (or
/// <c>DesktopObject</c>) uses it through its protected helpers without ever naming it. A page object
/// that already has a base class of its own takes an <see cref="ICamera"/> in its constructor and
/// calls it. A line of plain Playwright or UI Automation code puts itself on camera in place:
/// <c>locator.OnCamera(camera).ClickAsync()</c>. All three run this same object, so they produce the
/// same film.
/// </para>
/// <para>
/// Nothing here names a browser or a desktop. What is being filmed is an <see cref="ICameraTarget"/>,
/// and each platform says how to reach one of its own elements: Cueline for a Playwright locator,
/// Cueline.Desktop for a UI Automation element. The overloads that take those directly —
/// <c>camera.ClickAsync(locator)</c> — are extension methods in those packages, so a web story and
/// a desktop story are written with the same words.
/// </para>
/// <para>
/// Taken from the scene a story plays on (<see cref="IScene.Camera"/>) and safe to hold: it asks the
/// scene for the cursor, the tempo and the marks every time, so a new take — a new page, a restarted
/// application — is followed without anybody handing it a new camera.
/// </para>
/// </summary>
public interface ICamera
{
    /// <summary>
    /// Clicks, with the cursor travelling there first and a ring where it lands. Waits first until
    /// the target can take the click, because the click lands on a point on the screen, and a point
    /// does not wait.
    /// </summary>
    /// <param name="target">The element to act on.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ClickAsync(ICameraTarget target, CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes the cursor to the target and leaves it there, without clicking — the "look at this"
    /// gesture, for a narrator talking about something the viewer has to find.
    /// </summary>
    /// <param name="target">The element to act on.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task PointAtAsync(ICameraTarget target, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clicks the target, then types into it one character at a time. Typing is the only way a field
    /// is filled on camera: a whole value appearing at once looks like a paste from the clipboard and
    /// teaches the viewer nothing about where they are meant to type.
    /// </summary>
    /// <param name="target">The element to act on.</param>
    /// <param name="text">The text to type.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task TypeAsync(ICameraTarget target, string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clicks the target, empties it, then types into it one character at a time — what
    /// <see cref="TypeAsync"/> does, for a field that may already hold something.
    /// </summary>
    /// <param name="target">The element to act on.</param>
    /// <param name="text">The text to type.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task FillAsync(ICameraTarget target, string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// Brings the target into view and writes its box down for the current step, with no cursor and
    /// no light: for a step that only reads what is on screen but should still be framed — a
    /// close-up, an inset placed beside it, the picture in the guide.
    /// </summary>
    /// <param name="target">The element to act on.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task MarkAsync(ICameraTarget target, CancellationToken cancellationToken = default);

    /// <summary>
    /// Brings the target into view, writes its box down for the current step and lights it — with
    /// no cursor and no click. What a step's <see cref="Step.At(string, Func{Task})"/> usually does: the
    /// element lights up as the narrator says the word about it, while the cursor stays where the
    /// step's own action wants it.
    /// <para>
    /// By default only <see cref="MarkAsync"/>, for a camera written before this existed; the
    /// <see cref="Camera"/> Cueline makes lights the target as well.
    /// </para>
    /// </summary>
    /// <param name="target">The element to act on.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task LightAsync(ICameraTarget target, CancellationToken cancellationToken = default) => MarkAsync(target, cancellationToken);
}

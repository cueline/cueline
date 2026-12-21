using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// How the picture is composed around what is about to happen: the page travels to it, and it is
/// the only thing lit while it does.
/// <para>
/// Both exist for the viewer and neither changes what the application does. A run nobody is
/// watching uses <see cref="Hidden"/> and injects nothing — the same story runs far more often as
/// a plain test than as a film, and it has no business dimming an application then.
/// </para>
/// <para>
/// <b>This is not what stops a click missing.</b> Scrolling smoothly is a courtesy to the viewer;
/// getting the element into the viewport at all is correctness, and
/// <see cref="PlaywrightPageObject"/> sees to that separately, on every run, whether or not anybody is
/// looking. See <see cref="ScrollToAsync"/>.
/// </para>
/// </summary>
public interface IPlaywrightLook
{
    /// <summary>
    /// A look that does nothing, for runs nobody is watching.
    /// </summary>
    public static IPlaywrightLook Hidden { get; } = new NoLook();

    /// <summary>
    /// Travels the page until the element sits in the middle of whatever shows it — the window, or
    /// the nearest pane that can scroll.
    /// <para>
    /// The middle, rather than merely inside: an element at the very bottom edge is technically in
    /// view and useless on camera, and a sticky footer over it is indistinguishable from a missed
    /// click.
    /// </para>
    /// </summary>
    /// <param name="locator">The element.</param>
    /// <param name="duration">How long it takes.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ScrollToAsync(ILocator locator, TimeSpan duration, CancellationToken cancellationToken = default);

    /// <summary>Dims everything except one element, gliding there from whatever was lit before.</summary>
    /// <param name="locator">The element.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task LightAsync(ILocator locator, CancellationToken cancellationToken = default);

    /// <summary>Lets the light back up. Called when a step ends, not when its action does.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ReleaseAsync(CancellationToken cancellationToken = default);

    private sealed class NoLook : IPlaywrightLook
    {
        public Task ScrollToAsync(ILocator locator, TimeSpan duration, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task LightAsync(ILocator locator, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReleaseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// How the picture is composed around what is about to happen, in a page Selenium drives: the page
/// travels to the target and the target is lit. <see cref="SeleniumLook"/> is the one Cueline draws;
/// implement this to compose the picture some other way.
/// <para>
/// Both exist for the viewer and neither changes what the application does. A run nobody watches uses
/// <see cref="Hidden"/> and injects nothing.
/// </para>
/// </summary>
public interface ISeleniumLook
{
    /// <summary>A look that does nothing, for runs nobody is watching.</summary>
    public static ISeleniumLook Hidden { get; } = new NoLook();

    /// <summary>
    /// Travels the page until the element sits in the middle of whatever shows it, over
    /// <paramref name="duration"/>, and returns once it is there.
    /// </summary>
    /// <param name="element">The element to travel to.</param>
    /// <param name="duration">How long the travel takes.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ScrollToAsync(IWebElement element, TimeSpan duration, CancellationToken cancellationToken = default);

    /// <summary>Dims everything except one element, or outlines it — the project's <c>look.highlight</c>.</summary>
    /// <param name="element">The element to light.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task LightAsync(IWebElement element, CancellationToken cancellationToken = default);

    /// <summary>Lets the light back up. Called when a step ends, not when its action does.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ReleaseAsync(CancellationToken cancellationToken = default);

    /// <summary>Draws nothing, but still refuses a step without an element: that is a mistake in the story.</summary>
    private sealed class NoLook : ISeleniumLook
    {
        public Task ScrollToAsync(IWebElement element, TimeSpan duration, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(element);

            return Task.CompletedTask;
        }

        public Task LightAsync(IWebElement element, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(element);

            return Task.CompletedTask;
        }

        public Task ReleaseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

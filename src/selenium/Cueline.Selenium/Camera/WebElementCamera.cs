using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// Selenium elements on camera, without inheriting <see cref="SeleniumPageObject"/>.
/// <code>
/// // a page object with a base class of its own, handed the camera
/// await camera.ClickAsync(By.CssSelector("button.save"));
///
/// // a line of plain Selenium, put on camera where it stands
/// await driver.FindElement(By.Name("search")).OnCamera(Camera).TypeAsync("Kraków");
/// </code>
/// <para>
/// The same words as the Playwright package's <c>locator.OnCamera(camera)</c> and the desktop's, and
/// the same camera underneath, so the film is the same whichever is used. A <see cref="By"/> is looked
/// up anew on every call — the safe way, like a Playwright locator; an <see cref="IWebElement"/> is the
/// element found on the page it was found on.
/// </para>
/// </summary>
public static class WebElementCamera
{
    extension(IWebElement element)
    {
        /// <summary>This element on <paramref name="camera"/>: <c>element.OnCamera(camera).ClickAsync()</c>.</summary>
        /// <param name="camera">The camera of the Selenium stage the element's page is played on.</param>
        public CameraShot OnCamera(ICamera camera)
        {
            ArgumentNullException.ThrowIfNull(camera);

            return new CameraShot(camera, ElementTarget.Of(element));
        }
    }

    extension(By by)
    {
        /// <summary>What this finds, on <paramref name="camera"/>, looked up when the action runs.</summary>
        /// <param name="camera">The camera of the Selenium stage the page is played on.</param>
        public CameraShot OnCamera(ICamera camera)
        {
            ArgumentNullException.ThrowIfNull(camera);

            return new CameraShot(camera, ElementTarget.Of(by));
        }
    }

    extension(ICamera camera)
    {
        /// <inheritdoc cref="ICamera.ClickAsync"/>
        public Task ClickAsync(IWebElement element, CancellationToken cancellationToken = default) => Camera.Required(camera).ClickAsync(ElementTarget.Of(element), cancellationToken);

        /// <inheritdoc cref="ICamera.ClickAsync"/>
        public Task ClickAsync(By by, CancellationToken cancellationToken = default) => Camera.Required(camera).ClickAsync(ElementTarget.Of(by), cancellationToken);

        /// <inheritdoc cref="ICamera.PointAtAsync"/>
        public Task PointAtAsync(IWebElement element, CancellationToken cancellationToken = default) => Camera.Required(camera).PointAtAsync(ElementTarget.Of(element), cancellationToken);

        /// <inheritdoc cref="ICamera.PointAtAsync"/>
        public Task PointAtAsync(By by, CancellationToken cancellationToken = default) => Camera.Required(camera).PointAtAsync(ElementTarget.Of(by), cancellationToken);

        /// <inheritdoc cref="ICamera.TypeAsync"/>
        public Task TypeAsync(IWebElement element, string text, CancellationToken cancellationToken = default) => Camera.Required(camera).TypeAsync(ElementTarget.Of(element), text, cancellationToken);

        /// <inheritdoc cref="ICamera.TypeAsync"/>
        public Task TypeAsync(By by, string text, CancellationToken cancellationToken = default) => Camera.Required(camera).TypeAsync(ElementTarget.Of(by), text, cancellationToken);

        /// <inheritdoc cref="ICamera.FillAsync"/>
        public Task FillAsync(IWebElement element, string text, CancellationToken cancellationToken = default) => Camera.Required(camera).FillAsync(ElementTarget.Of(element), text, cancellationToken);

        /// <inheritdoc cref="ICamera.FillAsync"/>
        public Task FillAsync(By by, string text, CancellationToken cancellationToken = default) => Camera.Required(camera).FillAsync(ElementTarget.Of(by), text, cancellationToken);

        /// <inheritdoc cref="ICamera.MarkAsync"/>
        public Task MarkAsync(IWebElement element, CancellationToken cancellationToken = default) => Camera.Required(camera).MarkAsync(ElementTarget.Of(element), cancellationToken);

        /// <inheritdoc cref="ICamera.MarkAsync"/>
        public Task MarkAsync(By by, CancellationToken cancellationToken = default) => Camera.Required(camera).MarkAsync(ElementTarget.Of(by), cancellationToken);

        /// <inheritdoc cref="ICamera.LightAsync"/>
        public Task LightAsync(IWebElement element, CancellationToken cancellationToken = default) => Camera.Required(camera).LightAsync(ElementTarget.Of(element), cancellationToken);

        /// <inheritdoc cref="ICamera.LightAsync"/>
        public Task LightAsync(By by, CancellationToken cancellationToken = default) => Camera.Required(camera).LightAsync(ElementTarget.Of(by), cancellationToken);
    }
}

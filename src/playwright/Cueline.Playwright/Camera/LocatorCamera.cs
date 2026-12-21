using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// Playwright locators on camera, without inheriting <see cref="PlaywrightPageObject"/>.
/// <code>
/// // a page object with a base class of its own, handed the camera
/// await camera.ClickAsync(page.GetByRole(AriaRole.Button, new() { Name = "Save" }));
///
/// // a line of plain Playwright, put on camera where it stands
/// await page.GetByLabel("Name").OnCamera(Camera).TypeAsync("Ada");
/// </code>
/// <para>
/// Both run the same <see cref="ICamera"/> as <see cref="PlaywrightPageObject"/>'s helpers, so the film is
/// the same whichever is used. The UI Automation counterparts in Cueline.Desktop have the same names.
/// </para>
/// </summary>
public static class LocatorCamera
{
    extension(ILocator locator)
    {
        /// <summary>
        /// This locator on <paramref name="camera"/>: <c>locator.OnCamera(camera).ClickAsync()</c>.
        /// </summary>
        /// <param name="camera">The camera of the stage the locator's page is played on.</param>
        public CameraShot OnCamera(ICamera camera)
        {
            ArgumentNullException.ThrowIfNull(camera);

            return new CameraShot(camera, new LocatorTarget(locator));
        }
    }

    extension(ICamera camera)
    {
        /// <inheritdoc cref="ICamera.ClickAsync"/>
        public Task ClickAsync(ILocator locator, CancellationToken cancellationToken = default) => Camera.Required(camera).ClickAsync(new LocatorTarget(locator), cancellationToken);

        /// <inheritdoc cref="ICamera.PointAtAsync"/>
        public Task PointAtAsync(ILocator locator, CancellationToken cancellationToken = default) => Camera.Required(camera).PointAtAsync(new LocatorTarget(locator), cancellationToken);

        /// <inheritdoc cref="ICamera.TypeAsync"/>
        public Task TypeAsync(ILocator locator, string text, CancellationToken cancellationToken = default) => Camera.Required(camera).TypeAsync(new LocatorTarget(locator), text, cancellationToken);

        /// <inheritdoc cref="ICamera.FillAsync"/>
        public Task FillAsync(ILocator locator, string text, CancellationToken cancellationToken = default) => Camera.Required(camera).FillAsync(new LocatorTarget(locator), text, cancellationToken);

        /// <inheritdoc cref="ICamera.MarkAsync"/>
        public Task MarkAsync(ILocator locator, CancellationToken cancellationToken = default) => Camera.Required(camera).MarkAsync(new LocatorTarget(locator), cancellationToken);

        /// <inheritdoc cref="ICamera.LightAsync"/>
        public Task LightAsync(ILocator locator, CancellationToken cancellationToken = default) => Camera.Required(camera).LightAsync(new LocatorTarget(locator), cancellationToken);
    }
}

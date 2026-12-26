using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// What a step does to a control, on plain UI Automation: find it, travel to it, click it, type into
/// it — on camera, with the real pointer.
/// <para>
/// Extension methods on <see cref="AutomationElement"/> rather than a framework of control classes,
/// so they work with whatever already finds the controls: a page object of your own, another test
/// framework, three lines of UI Automation. <see cref="DesktopObject"/> is a convenience on top.
/// </para>
/// <para>
/// Every action here is the scene's <see cref="ICamera"/> filming one control — the same camera
/// a browser story uses — so <c>element.OnCamera(camera).ClickAsync()</c> and
/// <c>camera.ClickAsync(element)</c> read exactly like their browser counterparts.
/// </para>
/// </summary>
public static class AutomationElementExtensions
{
    extension(AutomationElement parent)
    {
        /// <summary>
        /// The first control under this one with this automation id, waiting for it to appear. Automation
        /// ids do not change with the interface language, which makes them the right thing to look for.
        /// </summary>
        public AutomationElement ById(string automationId, TimeSpan? timeout = null)
            => Find(parent, new PropertyCondition(AutomationElement.AutomationIdProperty, automationId), $"automation id '{automationId}'", timeout ?? DefaultTimeout);

        /// <summary>The first control under this one with this name, waiting for it to appear.</summary>
        public AutomationElement ByName(string name, TimeSpan? timeout = null)
            => Find(parent, new PropertyCondition(AutomationElement.NameProperty, name), $"name '{name}'", timeout ?? DefaultTimeout);

        /// <summary>
        /// This control on <paramref name="camera"/>: <c>element.OnCamera(camera).ClickAsync()</c> — the
        /// same words as a browser locator on camera.
        /// </summary>
        /// <param name="camera">The camera of the desktop stage the control's window is played on.</param>
        public CameraShot OnCamera(ICamera camera)
        {
            ArgumentNullException.ThrowIfNull(camera);

            return new CameraShot(camera, new ElementTarget(parent));
        }
    }

    extension(ICamera camera)
    {
        /// <inheritdoc cref="ICamera.ClickAsync"/>
        public Task ClickAsync(AutomationElement element, CancellationToken cancellationToken = default)
            => Camera.Required(camera).ClickAsync(new ElementTarget(element), cancellationToken);

        /// <inheritdoc cref="ICamera.PointAtAsync"/>
        public Task PointAtAsync(AutomationElement element, CancellationToken cancellationToken = default)
            => Camera.Required(camera).PointAtAsync(new ElementTarget(element), cancellationToken);

        /// <inheritdoc cref="ICamera.TypeAsync"/>
        public Task TypeAsync(AutomationElement element, string text, CancellationToken cancellationToken = default)
            => Camera.Required(camera).TypeAsync(new ElementTarget(element), text, cancellationToken);

        /// <inheritdoc cref="ICamera.FillAsync"/>
        public Task FillAsync(AutomationElement element, string text, CancellationToken cancellationToken = default)
            => Camera.Required(camera).FillAsync(new ElementTarget(element), text, cancellationToken);

        /// <inheritdoc cref="ICamera.MarkAsync"/>
        public Task MarkAsync(AutomationElement element, CancellationToken cancellationToken = default)
            => Camera.Required(camera).MarkAsync(new ElementTarget(element), cancellationToken);

        /// <inheritdoc cref="ICamera.LightAsync"/>
        public Task LightAsync(AutomationElement element, CancellationToken cancellationToken = default)
            => Camera.Required(camera).LightAsync(new ElementTarget(element), cancellationToken);
    }

    /// <summary>How long <see cref="ById"/> and <see cref="ByName"/> wait when not told: five seconds.</summary>
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Set while redaction looks for a control: <see cref="ById"/> and <see cref="ByName"/> look once and do not wait.</summary>
    internal static readonly AsyncLocal<bool> LookOnce = new();

    private static AutomationElement Find(AutomationElement parent, Condition condition, string what, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(parent);

        var until = Environment.TickCount64 + (long)timeout.TotalMilliseconds;

        while (true)
        {
            if (parent.FindFirst(TreeScope.Descendants, condition) is { } found)
                return found;

            if (LookOnce.Value || Environment.TickCount64 > until)
                throw new CuelineException($"No control with {what} appeared within {(long)timeout.TotalMilliseconds} ms.");

            Thread.Sleep(100);
        }
    }
}

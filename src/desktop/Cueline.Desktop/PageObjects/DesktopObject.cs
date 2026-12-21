using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// A window or a part of one, named in the words the product uses — the desktop's page object.
/// <para>
/// Given the stage, not a window: a new take restarts the application, and the window is looked up
/// fresh on every call. Everything here is a thin layer over
/// <see cref="AutomationElementExtensions"/>; write the same thing without this class whenever you
/// already have your own.
/// </para>
/// </summary>
public abstract class DesktopObject
{
    /// <summary>Remembers the stage. Nothing is looked up until an action runs.</summary>
    protected DesktopObject(IDesktopStage stage) => Stage = stage ?? throw new ArgumentNullException(nameof(stage));

    /// <summary>Where this is played.</summary>
    protected IDesktopStage Stage { get; }

    /// <summary>The application's window, as it is right now.</summary>
    protected AutomationElement Window => Stage.Window;

    /// <summary>A control in the window by its automation id, waiting for it to appear.</summary>
    protected AutomationElement ById(string automationId) => Window.ById(automationId);

    /// <summary>Travels to the control and clicks it.</summary>
    protected Task ClickAsync(AutomationElement element, CancellationToken cancellationToken = default) => Stage.Camera.ClickAsync(element, cancellationToken);

    /// <summary>Travels to the control without clicking.</summary>
    protected Task PointAtAsync(AutomationElement element, CancellationToken cancellationToken = default) => Stage.Camera.PointAtAsync(element, cancellationToken);

    /// <summary>Lights a control without travelling to it or clicking it. See <see cref="ICamera.LightAsync"/>.</summary>
    protected Task LightAsync(AutomationElement element, CancellationToken cancellationToken = default) => Stage.Camera.LightAsync(element, cancellationToken);

    /// <summary>Clicks the control and types into it.</summary>
    protected Task TypeAsync(AutomationElement element, string text, CancellationToken cancellationToken = default) => Stage.Camera.TypeAsync(element, text, cancellationToken);

    /// <summary>Waits until a control with this automation id is on screen — not off-screen, not missing.</summary>
    protected Task ExpectVisibleAsync(string automationId, CancellationToken cancellationToken = default)
        => WaitAsync(() => Window.FindFirst(TreeScope.Descendants, IdIs(automationId)) is { Current.IsOffscreen: false }, automationId, "appear", cancellationToken);

    /// <summary>Waits until no control with this automation id is on screen — off-screen, or gone.</summary>
    protected Task ExpectHiddenAsync(string automationId, CancellationToken cancellationToken = default)
        => WaitAsync(() => Window.FindFirst(TreeScope.Descendants, IdIs(automationId)) is null or { Current.IsOffscreen: true }, automationId, "go", cancellationToken);

    /// <summary>How long the expectations wait: as long as finding a control does.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private static PropertyCondition IdIs(string automationId) => new(AutomationElement.AutomationIdProperty, automationId);

    private static async Task WaitAsync(Func<bool> done, string automationId, string what, CancellationToken cancellationToken)
    {
        var until = Environment.TickCount64 + (long)Patience.TotalMilliseconds;

        while (!done())
        {
            if (Environment.TickCount64 > until)
                throw new CuelineException($"The control with automation id '{automationId}' did not {what} within {(long)Patience.TotalMilliseconds} ms.");

            await Task.Delay(100, cancellationToken);
        }
    }
}

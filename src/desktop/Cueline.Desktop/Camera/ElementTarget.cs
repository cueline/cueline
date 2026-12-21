using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// A UI Automation element, as the <see cref="Camera"/> films it.
/// <para>
/// The desktop's drawn cursor is the real pointer — <see cref="DesktopCursor"/> moves it and presses
/// it — so there is no second pointer to move or click here, and those two methods do nothing.
/// What is left is measuring the control in the recorded picture's pixels and typing into it with
/// real keys.
/// </para>
/// </summary>
internal sealed class ElementTarget : ICameraTarget
{
    private readonly AutomationElement _element;

    public ElementTarget(AutomationElement element) => _element = element ?? throw new ArgumentNullException(nameof(element));

    /// <summary>Nothing to ask: UI Automation has no trial click, and the pointer is real.</summary>
    public Task ReadyForClickAsync(IScene scene, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// The control's box, moved from the screen's coordinates to the picture's: everything Cueline
    /// writes down is relative to the recorded picture's top-left corner.
    /// </summary>
    public Task<TargetBox> FrameAsync(IScene scene, CancellationToken cancellationToken = default)
    {
        var stage = StageOf(scene);

        // The first thing every action on camera does: a recording stopped by the frame guard stops
        // the story here, rather than letting it play on to an empty film.
        (stage as IDesktopLight)?.ThrowIfInterrupted();

        return Task.FromResult(BoxOf(stage));
    }

    /// <summary>
    /// Lights the control — dims everything else, or draws a frame round it, as
    /// <c>"look": { "highlight": ... }</c> says — when anybody is filming.
    /// </summary>
    public Task LightAsync(IScene scene, CancellationToken cancellationToken = default)
    {
        var stage = StageOf(scene);

        if (stage is IDesktopLight light)
            light.Light(BoxOf(stage));

        return Task.CompletedTask;
    }

    /// <summary>The control's box in the picture's pixels, measured now.</summary>
    private TargetBox BoxOf(IDesktopStage stage)
    {
        var box = _element.Current.BoundingRectangle;

        if (box.IsEmpty || box.Width <= 0 || box.Height <= 0)
            throw new CuelineException(
                $"'{_element.Current.Name}' has no box on screen, so there is nowhere to send the pointer. " +
                "A control that is scrolled away or collapsed has to be brought into view by an earlier step.");

        var (left, top) = stage.Origin;

        return new TargetBox(box.X - left, box.Y - top, box.Width, box.Height);
    }

    /// <summary>Nothing: the drawn cursor is the real pointer, and it is already travelling.</summary>
    public Task MovePointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Nothing: the drawn cursor's press and release are the real click.</summary>
    public Task ClickPointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Empties the control through its value, which is how UI Automation sets a text box. A control
    /// with no value to set — a button, a label — cannot be emptied, and saying so beats typing
    /// after whatever it already holds.
    /// </summary>
    public Task ClearAsync(IScene scene, CancellationToken cancellationToken = default)
    {
        if (!_element.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern)
            || pattern is not ValuePattern value
            || value.Current.IsReadOnly)
            throw new CuelineException(
                $"'{_element.Current.Name}' has no value that can be set, so it cannot be emptied before typing. " +
                "Use TypeAsync for a control that starts empty.");

        value.SetValue(string.Empty);

        return Task.CompletedTask;
    }

    /// <summary>Real keys, one character at a time, at the tempo's pace.</summary>
    public Task TypeAsync(IScene scene, string text, CancellationToken cancellationToken = default)
        => Typing.EachAsync(
            text,
            scene.Tempo,
            character =>
            {
                // A character outside the first plane is two UTF-16 halves, sent back to back.
                foreach (var half in character)
                    Native.Character(half);
            },
            cancellationToken);

    /// <summary>
    /// The desktop stage behind the scene — the only kind that knows where the recorded picture is
    /// on the screen.
    /// </summary>
    private static IDesktopStage StageOf(IScene scene) => scene.As<IDesktopStage>(
        "A desktop control can only be filmed by the camera of a desktop stage.",
        "Use the Camera of the desktop test or desktop object.");
}

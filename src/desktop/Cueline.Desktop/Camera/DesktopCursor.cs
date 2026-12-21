namespace Cueline.Desktop;

/// <summary>
/// The real pointer. On a desktop there is no drawn cursor to keep in step with an invisible one:
/// what the viewer sees and what clicks are the same thing, so this moves it — smoothly when
/// somebody is watching, at once when nobody is.
/// </summary>
internal sealed class DesktopCursor(Func<(int X, int Y)> origin, ClickMark? click = null, Action? pressed = null) : ICursor
{
    /// <summary>Travels to a point in the picture, eased in and out, in about this many milliseconds.</summary>
    public async Task MoveToAsync(double x, double y, TimeSpan duration, CancellationToken cancellationToken = default)
    {
        var durationMs = (int)duration.TotalMilliseconds;

        var (left, top) = origin();
        var targetX = left + (int)Math.Round(x);
        var targetY = top + (int)Math.Round(y);

        Native.GetCursorPos(out var from);

        var steps = Math.Max(1, durationMs / StepMs);

        for (var i = 1; i <= steps; i++)
        {
            var eased = EaseInOut((double)i / steps);

            Native.SetCursorPos(
                from.X + (int)Math.Round((targetX - from.X) * eased),
                from.Y + (int)Math.Round((targetY - from.Y) * eased));

            if (i < steps)
                await Task.Delay(durationMs / steps, cancellationToken);
        }
    }

    /// <summary>Presses the left button where the pointer is, and leaves the click's ring there when asked to.</summary>
    public Task PressAsync(CancellationToken cancellationToken = default)
    {
        if (click is { Shown: true } && Native.GetCursorPos(out var at))
            Ripple.Show(at.X, at.Y, click);

        // Told before the press, so an outline starts to go in the frame the control starts to change.
        pressed?.Invoke();

        Native.Mouse(Native.MouseLeftDown);
        return Task.CompletedTask;
    }

    /// <summary>Lets the left button go.</summary>
    public Task ReleaseAsync(CancellationToken cancellationToken = default)
    {
        Native.Mouse(Native.MouseLeftUp);
        return Task.CompletedTask;
    }

    /// <summary>How long the pointer takes per step of a move: about one step a frame.</summary>
    private const int StepMs = 15;

    /// <summary>Quadratic ease in and out: slow away, quick across, slow to arrive.</summary>
    private static double EaseInOut(double t)
        => t < 0.5 ? 2 * t * t : 1 - (Math.Pow((-2 * t) + 2, 2) / 2);
}

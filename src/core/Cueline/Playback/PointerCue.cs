namespace Cueline;

/// <summary>
/// The wait a step owes its narrator in <see cref="ActionTiming.Auto"/>, spent at the step's first
/// pointer action rather than before the step.
/// <para>
/// Carried in the flow of the step's own action, so it reaches the camera whichever stage, page
/// object or engine the click comes through, and no other step's. Spent once: a step that clicks
/// twice waits before the first click, and the second follows at its own pace.
/// </para>
/// </summary>
internal sealed class PointerCue
{
    private static readonly AsyncLocal<PointerCue?> Current = new();

    private long _holdTicks;

    private PointerCue(TimeSpan hold) => _holdTicks = hold.Ticks;

    /// <summary>Owes <paramref name="hold"/> to the first pointer action in the current flow.</summary>
    public static IDisposable Arm(TimeSpan hold)
    {
        var previous = Current.Value;

        Current.Value = new PointerCue(hold);

        return new Disarm(previous);
    }

    /// <summary>Spends the wait, if one is owed in this flow and has not been spent yet.</summary>
    public static Task PassAsync(CancellationToken cancellationToken = default)
    {
        if (Current.Value is not { } cue)
            return Task.CompletedTask;

        var hold = Interlocked.Exchange(ref cue._holdTicks, 0);

        return hold > 0 ? Task.Delay(TimeSpan.FromTicks(hold), cancellationToken) : Task.CompletedTask;
    }

    private sealed class Disarm(PointerCue? previous) : IDisposable
    {
        public void Dispose() => Current.Value = previous;
    }
}

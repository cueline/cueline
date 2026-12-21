namespace Cueline.Tests;

/// <summary>
/// A clock that moves only when the code under test waits: each wait adds its span, and whatever a
/// test set for a moment now passed happens then, earliest first — a Sandbox that starts, a result
/// that is written — so a run of minutes is tested in no time.
/// </summary>
internal sealed class FakeClock
{
    private readonly List<(TimeSpan At, Action Do)> events = [];
    private TimeSpan elapsed;

    /// <summary>The moment it is now.</summary>
    public DateTimeOffset Now() => DateTimeOffset.UnixEpoch + elapsed;

    /// <summary>Does <paramref name="action"/> once the clock has passed <paramref name="at"/>.</summary>
    public void At(TimeSpan at, Action action) => events.Add((at, action));

    /// <summary>Waits <paramref name="span"/> at once, doing everything that fell due in it.</summary>
    public Task Delay(TimeSpan span)
    {
        elapsed += span;

        foreach (var due in events.Where(e => e.At <= elapsed).OrderBy(e => e.At).ToList())
        {
            due.Do();
            events.Remove(due);
        }

        return Task.CompletedTask;
    }
}

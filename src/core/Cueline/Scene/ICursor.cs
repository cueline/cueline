namespace Cueline;

/// <summary>
/// The cursor the viewer sees.
/// <para>
/// Playwright moves a real pointer and the page reacts to it, but screen recording captures none of
/// that: the finished film shows menus opening and buttons depressing with nothing visibly doing
/// it. So a cursor is drawn into the page and moved alongside the real one.
/// </para>
/// <para>
/// A run that is not being filmed uses <see cref="Hidden"/> and pays nothing — the same
/// story is often run as a plain test, and it should not inject anything into the application then.
/// </para>
/// </summary>
public interface ICursor
{
    /// <summary>
    /// A cursor that does nothing, for runs nobody is watching. The same story is often run as
    /// a plain test, and it has no business injecting anything into the application then.
    /// </summary>
    public static ICursor Hidden { get; } = new NoCursor();

    /// <summary>Travels to a point. Zero duration arrives immediately.</summary>
    /// <param name="x">Where, from the left of the picture, in its own pixels.</param>
    /// <param name="y">Where, from the top of the picture, in its own pixels.</param>
    /// <param name="duration">How long it takes.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task MoveToAsync(double x, double y, TimeSpan duration, CancellationToken cancellationToken = default);

    /// <summary>Presses: the arrow dips and a ring expands from its tip.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task PressAsync(CancellationToken cancellationToken = default);

    /// <summary>Releases.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ReleaseAsync(CancellationToken cancellationToken = default);

    private sealed class NoCursor : ICursor
    {
        public Task MoveToAsync(double x, double y, TimeSpan duration, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task PressAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReleaseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

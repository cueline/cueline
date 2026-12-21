namespace Cueline;

/// <summary>
/// What every test-framework adapter does around one story, whatever the framework calls its two
/// moments: open the run (after anything that has to happen first), close it (and anything that has
/// to happen after), and — for stories that share one desktop — wait for their turn and hand it on.
/// <para>
/// The nine adapters differ only in the attributes their framework wants. Everything that must
/// behave the same in all of them lives here, so a fix reaches every framework at once.
/// </para>
/// </summary>
/// <param name="exclusive">
/// The turn stories of this kind take one at a time, or <c>null</c> when they may run side by side.
/// </param>
internal sealed class StoryTurn(SemaphoreSlim? exclusive = null)
{
    /// <summary>
    /// The desktop's turn, one story at a time in the whole process: there is one screen, one pointer and
    /// one keyboard focus, whichever adapter a story inherits.
    /// </summary>
    public static SemaphoreSlim Desktop { get; } = new(1, 1);

    private bool _holding;

    /// <summary>
    /// Waits for the turn, then runs <paramref name="beforeOpen"/> and <paramref name="open"/>. When
    /// either fails the turn is handed on at once: a framework does not always tear down after a
    /// failed set-up, and the next story must not wait for ever.
    /// </summary>
    public async Task SetUpAsync(Func<Task> beforeOpen, Func<Task> open)
    {
        ArgumentNullException.ThrowIfNull(beforeOpen);
        ArgumentNullException.ThrowIfNull(open);

        if (exclusive is not null)
        {
            await exclusive.WaitAsync();
            _holding = true;
        }

        try
        {
            await beforeOpen();
            await open();
        }
        catch
        {
            LetGo();
            throw;
        }
    }

    /// <summary>
    /// Runs <paramref name="close"/>, then <paramref name="afterClose"/> even when closing failed, and
    /// hands the turn on. When both fail, both failures are reported together: the first usually
    /// explains the second.
    /// </summary>
    public async Task TearDownAsync(Func<Task> close, Func<Task> afterClose, string bothFailed)
    {
        try
        {
            await Teardown.BothAsync(close, afterClose, bothFailed);
        }
        finally
        {
            LetGo();
        }
    }

    /// <summary>
    /// Another story's steps played as an episode of this one: what it prepares, as one off-camera
    /// step, then its own steps.
    /// </summary>
    public static IEnumerable<Step> Episode(Func<Task> prepare, IEnumerable<Step> steps)
        => [Step.OffCamera(prepare), .. steps];

    private void LetGo()
    {
        if (!_holding)
            return;

        _holding = false;
        exclusive!.Release();
    }
}

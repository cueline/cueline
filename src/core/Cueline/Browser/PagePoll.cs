namespace Cueline;

/// <summary>
/// One pass of work repeated every few milliseconds while a story plays, until it is stopped — how a
/// browser package keeps finding the elements a story asked to cover. A pass that fails is tried again
/// at the next: the poll must outlive it.
/// </summary>
/// <param name="intervalMs">How long to wait before each pass.</param>
/// <param name="pass">One pass.</param>
internal sealed class PagePoll(int intervalMs, Func<Task> pass)
{
    private CancellationTokenSource? _polling;
    private Task? _poll;

    /// <summary>Starts polling, unless it already is.</summary>
    public void Start()
    {
        if (_polling is not null)
            return;

        _polling = new CancellationTokenSource();

        var token = _polling.Token;

        _poll = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(intervalMs, token);

                try
                {
                    await pass();
                }
#pragma warning disable CA1031 // Do not catch general exception types: one failed pass is tried again at the next.
                catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
                {
                    // Tried again at the next pass.
                }
            }
        }, token);
    }

    /// <summary>Stops polling and waits for the pass under way, if any; one that is not polling is fine.</summary>
    public async Task StopAsync()
    {
        if (_polling is null)
            return;

        await _polling.CancelAsync();

        try
        {
            await _poll!;
        }
        catch (OperationCanceledException)
        {
            // What stopping it is.
        }

        _polling.Dispose();
        _polling = null;
        _poll = null;
    }
}

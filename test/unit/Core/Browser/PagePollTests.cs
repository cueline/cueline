namespace Cueline.Tests;

/// <summary>Work repeated while a story plays — how a browser package keeps finding the elements to cover.</summary>
public sealed class PagePollTests
{
    private static async Task<bool> WithinAsync(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++)
            await Task.Delay(10, TestContext.Current.CancellationToken);

        return condition();
    }

    /// <summary>Why: one failed pass — a page navigating away mid-search — must not end the covering for the rest of the film.</summary>
    [Fact]
    public async Task A_failed_pass_is_tried_again()
    {
        var passes = 0;
        var poll = new PagePoll(1, () =>
        {
            Interlocked.Increment(ref passes);
            throw new InvalidOperationException("the page went away");
        });

        poll.Start();

        Assert.True(await WithinAsync(() => Volatile.Read(ref passes) >= 3));

        await poll.StopAsync();
    }

    /// <summary>Why: once stopped, no pass touches the page again, which may already be closed.</summary>
    [Fact]
    public async Task Nothing_runs_after_it_is_stopped()
    {
        var passes = 0;
        var poll = new PagePoll(1, () =>
        {
            Interlocked.Increment(ref passes);
            return Task.CompletedTask;
        });

        poll.Start();
        Assert.True(await WithinAsync(() => Volatile.Read(ref passes) > 0));

        await poll.StopAsync();
        var stoppedAt = Volatile.Read(ref passes);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(stoppedAt, Volatile.Read(ref passes));
    }

    /// <summary>Why: starting twice must not run two polls side by side; stopping one that never started is fine.</summary>
    [Fact]
    public async Task Starting_twice_runs_one_poll_and_stopping_an_idle_one_is_fine()
    {
        var running = 0;
        var most = 0;
        var poll = new PagePoll(1, async () =>
        {
            var now = Interlocked.Increment(ref running);
            InterlockedMax(ref most, now);
            await Task.Delay(2);
            Interlocked.Decrement(ref running);
        });

        await poll.StopAsync();

        poll.Start();
        poll.Start();
        await Task.Delay(100, TestContext.Current.CancellationToken);
        await poll.StopAsync();

        Assert.Equal(1, Volatile.Read(ref most));
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;

        do
        {
            seen = Volatile.Read(ref target);

            if (value <= seen)
                return;
        }
        while (Interlocked.CompareExchange(ref target, value, seen) != seen);
    }
}

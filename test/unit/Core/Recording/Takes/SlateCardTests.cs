namespace Cueline.Tests;

/// <summary>The clapperboard in a page, the same for every browser package.</summary>
public sealed class SlateCardTests
{
    [Fact]
    public async Task Shows_waits_for_the_paint_hides_and_reads_the_clock_once_it_is_gone()
    {
        var said = new List<string>();

        var clapped = await SlateCard.ClapInPageAsync(
            expression =>
            {
                said.Add(expression);
                return Task.CompletedTask;
            },
            TimeSpan.Zero,
            () => said.Count);

        Assert.Equal(
            [
                "window.__cuelineSlate.show('#ff00ff')",
                "window.__cuelineSlate.painted()",
                "window.__cuelineSlate.hide()",
                "window.__cuelineSlate.painted()",
            ],
            said);
        Assert.Equal(4, clapped);
    }

    [Fact]
    public async Task Stops_holding_the_card_when_the_run_is_cancelled()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SlateCard.ClapInPageAsync(
            _ => Task.CompletedTask, TimeSpan.FromSeconds(30), () => 0, cancel.Token));
    }
}

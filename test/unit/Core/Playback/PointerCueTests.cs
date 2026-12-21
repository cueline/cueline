namespace Cueline.Tests;

/// <summary>
/// The wait an instruction owes its sentence under <see cref="ActionTiming.Auto"/>: spent at the
/// first pointer action of the step, once, and only in the step that armed it.
/// </summary>
public sealed class PointerCueTests
{
    [Fact]
    public void Owes_nothing_when_nothing_is_armed()
        => Assert.True(PointerCue.PassAsync().IsCompleted);

    [Fact]
    public async Task Spends_the_wait_at_the_first_pointer_action_only()
    {
        using (PointerCue.Arm(TimeSpan.FromMilliseconds(150)))
        {
            var first = PointerCue.PassAsync();

            Assert.False(first.IsCompleted);
            Assert.True(PointerCue.PassAsync().IsCompleted);

            await first;
        }
    }

    [Fact]
    public async Task Gives_the_outer_wait_back_when_an_inner_one_is_disarmed()
    {
        using (PointerCue.Arm(TimeSpan.FromSeconds(30)))
        {
            using (PointerCue.Arm(TimeSpan.Zero))
                Assert.True(PointerCue.PassAsync().IsCompleted);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => PointerCue.PassAsync(new CancellationToken(canceled: true)));
        }
    }

    [Fact]
    public async Task Stops_waiting_when_the_run_is_cancelled()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        using (PointerCue.Arm(TimeSpan.FromSeconds(30)))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PointerCue.PassAsync(cancel.Token));
    }
}

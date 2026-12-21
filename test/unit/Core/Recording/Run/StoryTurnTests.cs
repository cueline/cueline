namespace Cueline.Tests;

public sealed class StoryTurnTests
{
    /// <summary>
    /// Why: a framework does not always tear down after a failed set-up. A desktop story whose
    /// application did not open must still hand the desktop on, or every story after it waits for ever.
    /// </summary>
    [Fact]
    public async Task A_failed_set_up_hands_the_turn_on()
    {
        var desktop = new SemaphoreSlim(1, 1);
        var first = new StoryTurn(desktop);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => first.SetUpAsync(() => Task.CompletedTask, () => throw new InvalidOperationException("No window.")));

        Assert.Equal(1, desktop.CurrentCount);
    }

    /// <summary>
    /// Why: what runs after the application closes cleans up beside it, so it has to run even when
    /// closing failed, and the turn is handed on either way.
    /// </summary>
    [Fact]
    public async Task Tearing_down_runs_what_comes_after_even_when_closing_failed()
    {
        var desktop = new SemaphoreSlim(1, 1);
        var turn = new StoryTurn(desktop);
        var after = false;

        await turn.SetUpAsync(() => Task.CompletedTask, () => Task.CompletedTask);
        Assert.Equal(0, desktop.CurrentCount);

        await Assert.ThrowsAsync<InvalidOperationException>(() => turn.TearDownAsync(
            () => throw new InvalidOperationException("Did not close."),
            () => { after = true; return Task.CompletedTask; },
            "Both failed."));

        Assert.True(after);
        Assert.Equal(1, desktop.CurrentCount);
    }

    /// <summary>Why: an episode prepares off camera first, then plays its own steps as they are.</summary>
    [Fact]
    public void An_episode_is_its_preparation_then_its_steps()
    {
        var own = Step.Do(() => Task.CompletedTask).Cue("en", "Own step.");

        var steps = StoryTurn.Episode(() => Task.CompletedTask, [own]).ToList();

        Assert.Equal(2, steps.Count);
        Assert.Equal(StepKind.OffCamera, steps[0].Kind);
        Assert.Same(own, steps[1]);
    }
}

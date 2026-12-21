using System.Diagnostics;

namespace Cueline.Tests;

/// <summary>
/// A run that is cancelled stops: the token handed to <see cref="Playback.PlayAsync"/> or to a camera
/// reaches every wait, so a cancelled film does not sit out the narration it was waiting for.
/// </summary>
public sealed class CancellationTests
{
    [Fact]
    public async Task Stops_waiting_for_the_narrator_when_the_run_is_cancelled()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var clock = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new PagelessStage().PlayAsync(
            [Step.Do(Nothing)],
            new PlayOptions { Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromSeconds(30) } },
            cancel.Token));

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"the run took {clock.Elapsed} to stop");
    }

    [Fact]
    public async Task Stops_a_hold_when_the_run_is_cancelled()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new PagelessStage().PlayAsync(
            [Step.Do(Nothing).Hold(TimeSpan.FromSeconds(30))],
            cancellationToken: cancel.Token));
    }

    [Fact]
    public async Task Plays_no_step_once_the_run_is_cancelled()
    {
        var played = false;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new PagelessStage().PlayAsync(
            [Step.Do(() => { played = true; return Task.CompletedTask; })],
            cancellationToken: new CancellationToken(canceled: true)));

        Assert.False(played);
    }

    [Fact]
    public async Task Hands_the_token_to_every_call_of_a_click()
    {
        using var cancel = new CancellationTokenSource();
        var seen = new List<CancellationToken>();
        var scene = new TokenScene(seen);

        await new Camera(scene).ClickAsync(new TokenTarget(seen), cancel.Token);

        Assert.Equal(8, seen.Count);
        Assert.All(seen, token => Assert.Equal(cancel.Token, token));
    }

    [Fact]
    public async Task Does_not_touch_the_target_of_a_cancelled_click()
    {
        var seen = new List<CancellationToken>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new Camera(new TokenScene(seen)).ClickAsync(new TokenTarget(seen), new CancellationToken(canceled: true)));

        Assert.Empty(seen);
    }

    [Fact]
    public void Refuses_a_hold_the_files_cannot_count()
        => Assert.Throws<ArgumentOutOfRangeException>(() => Step.Do(Nothing).Hold(TimeSpan.FromDays(25)));

    private static Task Nothing() => Task.CompletedTask;

    private sealed class TokenScene(List<CancellationToken> seen) : IScene
    {
        public Tempo Tempo => Tempo.Fast;

        public ICursor Cursor => new TokenCursor(seen);

        public Marks Marks { get; } = new();

        public IDisposable Hurry() => throw new NotSupportedException();

        public Task ReleaseLookAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class TokenCursor(List<CancellationToken> seen) : ICursor
    {
        public Task MoveToAsync(double x, double y, TimeSpan duration, CancellationToken cancellationToken = default) => Note(cancellationToken);

        public Task PressAsync(CancellationToken cancellationToken = default) => Note(cancellationToken);

        public Task ReleaseAsync(CancellationToken cancellationToken = default) => Note(cancellationToken);

        private Task Note(CancellationToken token)
        {
            lock (seen)
                seen.Add(token);

            return Task.CompletedTask;
        }
    }

    private sealed class TokenTarget(List<CancellationToken> seen) : ICameraTarget
    {
        public Task ReadyForClickAsync(IScene scene, CancellationToken cancellationToken = default) => Note(cancellationToken);

        public async Task<TargetBox> FrameAsync(IScene scene, CancellationToken cancellationToken = default)
        {
            await Note(cancellationToken);

            return new TargetBox(10, 10, 20, 20);
        }

        public Task LightAsync(IScene scene, CancellationToken cancellationToken = default) => Note(cancellationToken);

        public Task MovePointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Note(cancellationToken);

        public Task ClickPointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Note(cancellationToken);

        public Task ClearAsync(IScene scene, CancellationToken cancellationToken = default) => Note(cancellationToken);

        public Task TypeAsync(IScene scene, string text, CancellationToken cancellationToken = default) => Note(cancellationToken);

        private Task Note(CancellationToken token)
        {
            lock (seen)
                seen.Add(token);

            return Task.CompletedTask;
        }
    }
}

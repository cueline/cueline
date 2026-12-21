namespace Cueline.Tests;

/// <summary>What <see cref="ICamera"/> does by itself for a camera that does not say otherwise.</summary>
public sealed class CameraDefaultsTests
{
    private sealed class MarkingCamera : ICamera
    {
        public List<ICameraTarget> Marked { get; } = [];

        public Task ClickAsync(ICameraTarget target, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task PointAtAsync(ICameraTarget target, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task TypeAsync(ICameraTarget target, string text, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task FillAsync(ICameraTarget target, string text, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task MarkAsync(ICameraTarget target, CancellationToken cancellationToken = default)
        {
            Marked.Add(target);

            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Why: a camera written before lighting existed has to keep working: lighting a target it does not
    /// know how to light marks it, so the close-up still finds its box.
    /// </summary>
    [Fact]
    public async Task Lighting_a_target_marks_it_when_the_camera_has_no_light_of_its_own()
    {
        ICamera camera = new MarkingCamera();
        var target = new Target();

        await camera.LightAsync(target, TestContext.Current.CancellationToken);

        Assert.Same(target, Assert.Single(((MarkingCamera)camera).Marked));
    }

    private sealed class Target : ICameraTarget
    {
        public Task ReadyForClickAsync(IScene scene, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<TargetBox> FrameAsync(IScene scene, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task LightAsync(IScene scene, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task MovePointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ClickPointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ClearAsync(IScene scene, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task TypeAsync(IScene scene, string text, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

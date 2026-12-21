namespace Cueline;

/// <summary>
/// The <see cref="ICamera"/> of a scene: the one place that decides what happens, and in what order,
/// when a story touches something on camera.
/// <para>
/// The order is the whole point, and it is the same on every platform:
/// </para>
/// <list type="number">
/// <item>wait until the target can take a click (before a click only);</item>
/// <item>bring it into view and measure it — measured <b>after</b> it is in view, because a box
/// measured below the fold is a coordinate a click lands on nothing at;</item>
/// <item>write the box down for the step (<see cref="Marks"/>), which is what frames a close-up;</item>
/// <item>light it, then travel the drawn cursor and the real pointer there together — in parallel,
/// because they are meant to be the same cursor and arriving at different times gives that away;</item>
/// <item>press the drawn cursor, click for real, release.</item>
/// </list>
/// <para>
/// Holds the scene and nothing taken from it. The cursor, the tempo and the marks are asked for on
/// every call, so a camera made before the browser is open — while a story is being read — and
/// kept across a new take is always filming the page the run is on now.
/// </para>
/// </summary>
public sealed class Camera : ICamera
{
    private readonly IScene _scene;

    /// <summary><paramref name="camera"/>, refused when it is missing: what the engines' camera extensions film with.</summary>
    internal static ICamera Required(ICamera camera)
    {
        ArgumentNullException.ThrowIfNull(camera);

        return camera;
    }

    /// <summary>A camera filming <paramref name="scene"/>.</summary>
    public Camera(IScene scene) => _scene = scene ?? throw new ArgumentNullException(nameof(scene));

    /// <summary>
    /// One shot at a time per scene. A step's word (<see cref="Step.At(string, Func{Task})"/>) may light
    /// an element while the step's own action is clicking another: scrolling the page between a
    /// click's measuring and its landing would send the click to where the button was. So each shot —
    /// frame, light, travel, press — finishes before the next one starts, whichever camera asks.
    /// </summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IScene, SemaphoreSlim> Shots = [];

    private async Task ShootAsync(Func<Task> shot, CancellationToken cancellationToken)
    {
        var gate = Shots.GetValue(_scene, static _ => new SemaphoreSlim(1, 1));

        await gate.WaitAsync(cancellationToken);

        try
        {
            await shot();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task ClickAsync(ICameraTarget target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);

        // The wait an instruction owes its sentence (ActionTiming.Auto), spent here and not before the
        // step, so whatever the step showed before reaching for the pointer is on screen as the
        // sentence starts. Outside the shot: a word lighting something meanwhile is not held up by it.
        await PointerCue.PassAsync(cancellationToken);

        await ShootAsync(async () =>
        {
            await target.ReadyForClickAsync(_scene, cancellationToken);

            var (x, y) = await FrameAsync(target, cancellationToken);

            await target.LightAsync(_scene, cancellationToken);
            await TravelAsync(target, x, y, cancellationToken);
            await _scene.Cursor.PressAsync(cancellationToken);
            await target.ClickPointerAsync(_scene, x, y, cancellationToken);
            await _scene.Cursor.ReleaseAsync(cancellationToken);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task PointAtAsync(ICameraTarget target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);

        return ShootAsync(async () =>
        {
            var (x, y) = await FrameAsync(target, cancellationToken);

            await target.LightAsync(_scene, cancellationToken);
            await TravelAsync(target, x, y, cancellationToken);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task TypeAsync(ICameraTarget target, string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(text);

        await ClickAsync(target, cancellationToken);
        await target.TypeAsync(_scene, text, cancellationToken);
    }

    /// <inheritdoc />
    public async Task FillAsync(ICameraTarget target, string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(text);

        await ClickAsync(target, cancellationToken);
        await target.ClearAsync(_scene, cancellationToken);
        await target.TypeAsync(_scene, text, cancellationToken);
    }

    /// <inheritdoc />
    public Task MarkAsync(ICameraTarget target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);

        return ShootAsync(() => FrameAsync(target, cancellationToken), cancellationToken);
    }

    /// <inheritdoc />
    public Task LightAsync(ICameraTarget target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);

        return ShootAsync(async () =>
        {
            await FrameAsync(target, cancellationToken);
            await target.LightAsync(_scene, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    /// Brings the target into view, measures it, and keeps the box. Kept rather than thrown away:
    /// this is the only place that knows what a step reached for — a step is a lambda, and from the
    /// outside there is no telling — and it is what lets the renderer frame a close-up on it.
    /// </summary>
    private async Task<(double X, double Y)> FrameAsync(ICameraTarget target, CancellationToken cancellationToken)
    {
        var box = await target.FrameAsync(_scene, cancellationToken);

        _scene.Marks.Note(box.X, box.Y, box.Width, box.Height);

        return box.Centre;
    }

    /// <summary>
    /// Moves both cursors at once: the drawn one, which the viewer follows, and the real one, which
    /// is the only one the application can react to.
    /// </summary>
    private Task TravelAsync(ICameraTarget target, double x, double y, CancellationToken cancellationToken)
        => Task.WhenAll(
            _scene.Cursor.MoveToAsync(x, y, _scene.Tempo.CursorTravel, cancellationToken),
            target.MovePointerAsync(_scene, x, y, cancellationToken));
}

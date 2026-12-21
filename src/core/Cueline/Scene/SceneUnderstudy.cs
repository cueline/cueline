namespace Cueline;

/// <summary>
/// The part every engine's stand-in stage shares: the stage a story is handed before there is a
/// browser or an application, passing everything through to the real one once it exists, and asking
/// for it anew each time — a new take replaces it. See <c>Cueline.Playwright.Understudy</c>.
/// </summary>
/// <typeparam name="TScene">The engine's own stage.</typeparam>
/// <param name="scene">Finds the real stage; fails with the engine's own explanation while there is none.</param>
internal abstract class SceneUnderstudy<TScene>(Func<TScene> scene)
    where TScene : IScene
{
    private Camera? _camera;

    /// <inheritdoc cref="IScene.Tempo" />
    public Tempo Tempo => Real.Tempo;

    /// <inheritdoc cref="IScene.Cursor" />
    public ICursor Cursor => Real.Cursor;

    /// <inheritdoc cref="IScene.Marks" />
    public Marks Marks => Real.Marks;

    /// <summary>A camera filming this stand-in, so it can be handed out while the story is read.</summary>
    public ICamera Camera => _camera ??= new Camera((IScene)this);

    /// <inheritdoc cref="IScene.Hurry" />
    public IDisposable Hurry() => Real.Hurry();

    /// <inheritdoc cref="IScene.RedactAsync" />
    public Task RedactAsync(IReadOnlyList<Redaction> redactions, CancellationToken cancellationToken = default) => Real.RedactAsync(redactions, cancellationToken);

    /// <inheritdoc cref="IScene.RefreshRedactionAsync" />
    public Task RefreshRedactionAsync(CancellationToken cancellationToken = default) => Real.RefreshRedactionAsync(cancellationToken);

    /// <summary>The real stage, asked for anew each time.</summary>
    protected TScene Real => scene();
}

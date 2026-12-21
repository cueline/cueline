using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>The desktop scene of one run: the window, the pointer, the tempo, the marks, the light.</summary>
internal sealed class DesktopStage : IDesktopStage, IDesktopLight, IDesktopPicture
{
    private readonly Tempo _tempo;

    private readonly HurryCount _hurrying = new();

    private Camera? _camera;

    private string? _interruption;

    public DesktopStage(AutomationElement window, (int X, int Y) origin, (int Width, int Height) size, Tempo tempo, ClickMark? click = null)
    {
        Window = window;
        Origin = origin;
        Size = size;
        _tempo = tempo;
        Cursor = new DesktopCursor(() => Origin, click, () => Look?.Clicked());
    }

    public AutomationElement Window { get; private set; }

    public (int X, int Y) Origin { get; private set; }

    /// <inheritdoc />
    public (int Width, int Height) Size { get; }

    public Tempo Tempo => _hurrying.IsHurrying ? Tempo.Fast : _tempo;

    public ICursor Cursor { get; }

    public Marks Marks { get; } = new();

    public ICamera Camera => _camera ??= new Camera(this);

    /// <summary>
    /// Whether what is played now is off camera — cut out of the film — so nothing is composed for
    /// it, and nothing that comes over it matters to the frame guard.
    /// </summary>
    public bool Hurrying => _hurrying.IsHurrying;

    /// <summary>
    /// The light over this take's picture, or <c>null</c> when nothing is filmed. Set by the session
    /// for each take, because each take's picture is somewhere new.
    /// </summary>
    internal DesktopLook? Look { get; set; }

    /// <summary>Lets go of the light, and stops the story if its recording was stopped.</summary>
    public Task ReleaseLookAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfInterrupted();

        Look?.Release();

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Light(TargetBox box)
    {
        // Off camera nothing is composed: that stretch is cut out of the film.
        if (!Hurrying)
            Look?.Light(box);
    }

    /// <inheritdoc />
    public void ThrowIfInterrupted()
    {
        if (Volatile.Read(ref _interruption) is not { } why)
            return;

        throw new FrameGuardStoppedException(why);
    }

    /// <summary>Covers windows over what is not to be shown, or <c>null</c> on a plain test run whose picture leaves nothing.</summary>
    internal DesktopRedactor? Redactor { get; set; }

    /// <summary>Covers what a step asked to be covered, on a run whose picture is shown. See <see cref="DesktopRedactor"/>.</summary>
    public Task RedactAsync(IReadOnlyList<Redaction> redactions, CancellationToken cancellationToken = default) => Redactor?.AddAsync(redactions, cancellationToken) ?? Task.CompletedTask;

    /// <inheritdoc />
    public Task RefreshRedactionAsync(CancellationToken cancellationToken = default) => Redactor?.RefreshAsync(cancellationToken) ?? Task.CompletedTask;

    public IDisposable Hurry() => _hurrying.Begin();

    /// <summary>
    /// Says the recording was stopped, and why: the next action on camera, or the end of the step,
    /// stops the story with this message. Called from the frame guard's thread.
    /// </summary>
    internal void Interrupt(string why) => Interlocked.CompareExchange(ref _interruption, why, null);

    /// <summary>Points the stage at a restarted application's window — what a new take does.</summary>
    internal void MoveTo(AutomationElement window, (int X, int Y) origin)
    {
        Window = window;
        Origin = origin;
    }
}

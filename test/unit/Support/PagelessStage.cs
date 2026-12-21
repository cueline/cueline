using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary>
/// A stage with no browser behind it. Nothing in playback is allowed to need one, and this is what
/// enforces it: reaching for the page throws instead of quietly working.
/// <para>
/// No pauses either. These tests assert on timing, and a beat after every step would only make them
/// slower and shakier.
/// </para>
/// </summary>
internal sealed class PagelessStage : IPlaywrightStage
{
    private readonly Tempo tempo = Tempo.Human with { PauseAfterStep = TimeSpan.Zero };

    private int hurrying;

    /// <summary>How many stretches of hurrying this stage has been asked for, in total.</summary>
    public int Hurries { get; private set; }

    /// <summary>Whether it is hurrying right now.</summary>
    public bool Hurrying => hurrying > 0;

    public IPage Page => throw new InvalidOperationException("Playback reached for the page.");

    public Tempo Tempo => hurrying > 0 ? Tempo.Fast : tempo;

    public ICursor Cursor => ICursor.Hidden;

    public IPlaywrightLook Look => IPlaywrightLook.Hidden;

    public Marks Marks { get; } = new();

    public IDisposable Hurry()
    {
        hurrying++;
        Hurries++;

        return new Hurried(this);
    }

    private sealed class Hurried(PagelessStage stage) : IDisposable
    {
        public void Dispose() => stage.hurrying--;
    }
}

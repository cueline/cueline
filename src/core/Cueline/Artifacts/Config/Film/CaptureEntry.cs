namespace Cueline.Artifacts;

/// <summary>The size of the picture.</summary>
internal sealed record CaptureEntry
{
    /// <summary>The picture's size when neither the project nor the story names one.</summary>
    public const int DefaultWidth = 1920, DefaultHeight = 1080;

    /// <summary>Width of the finished film in pixels.</summary>
    public int Width { get; init; } = DefaultWidth;

    /// <summary>Height of the finished film in pixels.</summary>
    public int Height { get; init; } = DefaultHeight;

    /// <summary>
    /// How much larger the application appears in the film than on the screen it was recorded on.
    /// <para>
    /// At 1 the window is as large as the film. At 1.5 a 1920×1080 film is recorded from a window of
    /// 1280×720 and scaled up, so every control and every letter is half as large again. An
    /// application laid out for an ordinary window looks lost and tiny spread over a full-HD one;
    /// this is how it is shown at the size it was made for, and still filling the picture.
    /// </para>
    /// </summary>
    public double Zoom { get; init; } = 1;

    /// <summary>Width of the window, or the page, as it is recorded: the film's width over the zoom.</summary>
    public int RecordedWidth => Recorded(Width);

    /// <summary>Height of the window, or the page, as it is recorded: the film's height over the zoom.</summary>
    public int RecordedHeight => Recorded(Height);

    // Even, because the encoder will not take an odd size.
    private int Recorded(int size)
        => Zoom > 0 ? (int)Math.Round(size / Zoom / 2) * 2 : size;
}

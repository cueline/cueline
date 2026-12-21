namespace Cueline.Render.Speech;

/// <summary>Something that can say how long an audio file lasts.</summary>
internal interface IDurationProbe
{
    /// <summary>Length of a file, in milliseconds.</summary>
    Task<int> MeasureAsync(string path, CancellationToken cancellationToken);
}

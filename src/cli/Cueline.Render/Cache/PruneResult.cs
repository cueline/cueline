using System.Globalization;

namespace Cueline.Render;

/// <summary>How many files, and how many bytes.</summary>
/// <param name="Files">How many files.</param>
/// <param name="Bytes">How many bytes they took.</param>
internal readonly record struct PruneResult(int Files, long Bytes)
{
    /// <summary>Both counts added together.</summary>
    public static PruneResult operator +(PruneResult a, PruneResult b) => new(a.Files + b.Files, a.Bytes + b.Bytes);

    /// <summary>The size, the way a person reads it: <c>12.4 MB</c>.</summary>
    public string Size => Bytes switch
    {
        < 1024 => string.Create(CultureInfo.InvariantCulture, $"{Bytes} B"),
        < 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{Bytes / 1024.0:0.#} KB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{Bytes / (1024.0 * 1024):0.#} MB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{Bytes / (1024.0 * 1024 * 1024):0.##} GB"),
    };
}

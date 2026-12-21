using System.Globalization;

namespace Cueline;

/// <summary>
/// The names of the lossless recordings each take is written to (<c>take-*.mkv</c>), in one place for
/// every engine — the names a run writes and the names a new run clears.
/// </summary>
internal static class TakeFiles
{
    /// <summary>Every lossless take in a folder, as a search pattern.</summary>
    public const string Pattern = "take-*.mkv";

    /// <summary>
    /// A name no earlier take in the folder has: the take's number and a random part. What a browser run
    /// records to, whose folder may hold takes from runs before it.
    /// </summary>
    /// <param name="take">The take's number, from 0.</param>
    public static string Unique(int take)
        => string.Create(CultureInfo.InvariantCulture, $"take-{take}-{Guid.NewGuid():N}.mkv");

    /// <summary>The take's number alone, counted from 1: what a desktop run records to, overwriting the last run's.</summary>
    /// <param name="take">The take's number, from 1.</param>
    public static string Numbered(int take)
        => string.Create(CultureInfo.InvariantCulture, $"take-{take:00}.mkv");

    /// <summary>Removes the takes an earlier run left in <paramref name="folder"/>, with any other files matching <paramref name="alsoMatching"/>.</summary>
    /// <param name="folder">Cueline's own recording folder; a folder that is not there holds nothing to remove.</param>
    /// <param name="alsoMatching">More search patterns to remove.</param>
    public static void Clear(string folder, params string[] alsoMatching)
    {
        if (!Directory.Exists(folder))
            return;

        foreach (var pattern in alsoMatching.Append(Pattern))
        {
            foreach (var video in Directory.EnumerateFiles(folder, pattern))
                File.Delete(video);
        }
    }
}

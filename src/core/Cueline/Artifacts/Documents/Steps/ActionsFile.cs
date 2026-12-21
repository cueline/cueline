using System.Globalization;
using System.Security.Cryptography;

namespace Cueline.Artifacts;

/// <summary>
/// Reads and writes the measured length of each step's action. See <see cref="ActionsDocument"/>
/// for what they are for.
/// </summary>
internal static class ActionsFile
{
    /// <summary>Name this file always has, inside a story's folder.</summary>
    public const string FileName = "actions.json";

    /// <summary>
    /// The measurements, or <c>null</c> when there are none for this story.
    /// <para>
    /// Measurements taken from a different version of the story are treated as absent rather than
    /// as wrong. Inserting one step shifts every number after it, and timings that are quietly off
    /// by one step are worse than no timings at all.
    /// </para>
    /// </summary>
    public static IReadOnlyDictionary<int, int>? TryRead(string directory, string storyFingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        var path = Path.Combine(directory, FileName);

        if (!File.Exists(path))
            return null;

        var document = Json.Read<ActionsDocument>(path);

        if (!string.Equals(document.Story, storyFingerprint, StringComparison.Ordinal))
            return null;

        var measured = new Dictionary<int, int>();

        foreach (var (step, ms) in document.Steps)
        {
            if (int.TryParse(step, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                measured[number] = ms;
        }

        return measured.Count > 0 ? measured : null;
    }

    /// <summary>Writes what a measuring run found, and returns where it landed.</summary>
    public static string Write(Timeline timeline, string storyFingerprint, string directory)
    {
        ArgumentNullException.ThrowIfNull(timeline);

        var steps = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var step in timeline.Steps)
            steps[step.Number.ToString(CultureInfo.InvariantCulture)] = step.ActionEndMs - step.StartMs;

        return Json.Write(
            new ActionsDocument(Json.FormatVersion, storyFingerprint, steps), directory, FileName);
    }

    /// <summary>
    /// What makes one version of a story the same as another: the file the reader produced from it.
    /// Anything that changes a step, a sentence or their order changes this.
    /// </summary>
    public static string Fingerprint(string directory)
    {
        var path = Path.Combine(directory, StepsFile.FileName);

        if (!File.Exists(path))
            return string.Empty;

        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    }
}

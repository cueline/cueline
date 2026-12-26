namespace Cueline.Artifacts;

/// <summary>
/// Reads and writes how many places a run covered. See <see cref="RedactionsDocument"/>.
/// </summary>
internal static class RedactionsFile
{
    /// <summary>Name this file always has, in the run's own folder.</summary>
    public const string FileName = "redactions.json";

    /// <summary>Writes the count, and returns where it landed.</summary>
    public static string Write(
        int places, string directory, IReadOnlyList<UnreadSelector>? unread = null, IReadOnlyList<UnreadSelector>? missing = null,
        IReadOnlyList<string>? warnings = null)
        => Json.Write(
            new RedactionsDocument(
                Json.FormatVersion, places, unread is { Count: > 0 } ? unread : null, missing is { Count: > 0 } ? missing : null,
                warnings is { Count: > 0 } ? warnings : null),
            directory,
            FileName);

    /// <summary>What a run wrote, or <c>null</c> when it wrote nothing.</summary>
    public static RedactionsDocument? Read(string directory)
    {
        var path = Path.Combine(directory, FileName);

        return File.Exists(path) ? Json.Read<RedactionsDocument>(path) : null;
    }

    /// <summary>
    /// The count a run wrote, or <c>null</c> when it covered nothing because nothing was asked for.
    /// </summary>
    public static int? TryRead(string directory) => Read(directory)?.Places;

    /// <summary>
    /// Removes what an earlier run wrote, so a run that covered nothing never reports the last one's count.
    /// </summary>
    public static void Clear(string directory)
    {
        var path = Path.Combine(directory, FileName);

        if (File.Exists(path))
            File.Delete(path);
    }
}

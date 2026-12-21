namespace Cueline.Artifacts;

/// <summary>How long what is cached is kept: <c>"cache": { "retentionDays": 90 }</c>.</summary>
internal sealed record CacheEntry
{
    /// <summary>How long a project keeps what it has not used, unless it says otherwise.</summary>
    public const int DefaultRetentionDays = 90;

    /// <summary>
    /// How many days a spoken clip or a story's working files are kept after they were last used.
    /// <c>0</c> keeps everything for ever.
    /// <para>
    /// Counted from the last use, not from when it was made: a clip that is in every film is never
    /// thrown away, and a sentence rewritten months ago eventually is. Only the project's own cache
    /// folder is ever pruned — a speech cache shared through <c>cacheDirectory</c> somewhere else is
    /// somebody else's too, and is left alone.
    /// </para>
    /// </summary>
    public int RetentionDays { get; init; } = DefaultRetentionDays;
}

using System.Text.RegularExpressions;

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// Throws away what a project has not used for <c>cache.retentionDays</c>, and measures what is left.
/// <para>
/// <b>Only in a folder Cueline owns, and only what Cueline itself put there.</b> The cache has to
/// carry the tag Cueline writes when it makes the folder (<see cref="ProjectPaths.CacheTagFileName"/>);
/// a folder somebody pointed <c>paths.cache</c> at that held their own files has none, and is left
/// alone with a warning. Inside it a spoken clip is pruned by its name, which is a hash no person
/// would give a file; a story's working folder only when nothing in it has been touched for the whole
/// period; a temporary file only when it is named <c>cueline-*</c> and a day old. Anything reached
/// through a link — a junction or a symbolic link — is somebody else's too, and is never followed or
/// deleted. A speech cache moved outside the project's cache with <c>cacheDirectory</c> is shared and
/// never pruned from here.
/// </para>
/// <para>
/// Run <b>after</b> a command has used the cache, never before: a clip restored from a backup or a
/// build cache arrives with the date it was archived, and only being used marks it as wanted.
/// </para>
/// </summary>
internal static partial class CacheRetention
{
    /// <summary>How old a temporary file may get before it is taken for one a dead run left behind.</summary>
    public static readonly TimeSpan TemporaryLifetime = TimeSpan.FromDays(1);

    /// <summary>What a story folder is renamed to while it is deleted, so it is never left half there.</summary>
    internal const string TombstonePrefix = ".deleting-";

    /// <summary>
    /// Prunes the project's cache of everything unused for longer than it keeps things.
    /// </summary>
    /// <param name="paths">The project's folders.</param>
    /// <param name="retentionDays">How many days unused files are kept; <c>0</c> keeps everything.</param>
    /// <param name="now">What time it is — passed in, so a test does not have to wait three months.</param>
    public static PruneReport Prune(ProjectPaths paths, int retentionDays, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var report = new PruneReport();

        if (!Directory.Exists(paths.Cache))
            return report;

        if (IsLink(paths.Cache))
            return report.Warn($"The cache '{paths.Cache}' is a link to another folder, so it is shared; nothing was pruned.");

        if (!paths.CacheIsOwn)
            return report.Warn(
                $"The cache '{paths.Cache}' has no {ProjectPaths.CacheTagFileName}, so Cueline did not make it; " +
                $"nothing was pruned. Point \"paths.cache\" at a folder of its own, or add the tag if the folder is Cueline's.");

        var utc = now.ToUniversalTime();

        // Temporary files go whatever the retention says: nothing is kept there on purpose.
        if (!IsLink(paths.Temporary))
            PruneFiles(paths.Temporary, utc - TemporaryLifetime, name => name.StartsWith("cueline-", StringComparison.Ordinal), report);

        if (retentionDays <= 0)
            return report;

        var cutoff = utc - TimeSpan.FromDays(retentionDays);

        if (paths.SpeechIsOwn && !IsLink(paths.Speech))
            PruneFiles(paths.Speech, cutoff, name => ClipName().IsMatch(name), report);

        if (Directory.Exists(paths.Work) && !IsLink(paths.Work))
            PruneWork(paths.Work, cutoff, report);

        return report;
    }

    /// <summary>How many files the cache holds and how much room they take, or nothing when it is not there yet.</summary>
    public static PruneResult Measure(string folder)
    {
        if (!Directory.Exists(folder))
            return new PruneResult(0, 0);

        var files = Files(new DirectoryInfo(folder)).ToList();

        return new PruneResult(files.Count, files.Sum(f => f.Length));
    }

    private static void PruneWork(string work, DateTime cutoff, PruneReport report)
    {
        foreach (var story in new DirectoryInfo(work).EnumerateDirectories())
        {
            // What an earlier pruning renamed and could not finish deleting.
            if (story.Name.StartsWith(TombstonePrefix, StringComparison.Ordinal))
            {
                if (!HasLink(story))
                    TryDelete(() => story.Delete(recursive: true));

                continue;
            }

            // A linked story folder, or one with a link inside, holds somebody else's files.
            if (IsLink(story) || HasLink(story))
                continue;

            var files = Files(story).ToList();

            foreach (var file in files)
                file.Refresh();

            if (files.Count > 0 && files.Max(f => f.LastWriteTimeUtc) >= cutoff)
                continue;

            // Renamed first: a rename either happens or does not, and fails while anything in the
            // folder is open. Deleting in place could stop halfway and leave a story with its
            // recording gone and its timeline still pointing at it.
            var tombstone = Path.Combine(work, $"{TombstonePrefix}{story.Name}-{Guid.NewGuid():N}");

            if (!TryDelete(() => story.MoveTo(tombstone)))
                continue;

            var bytes = files.Sum(f => f.Length);

            if (TryDelete(() => Directory.Delete(tombstone, recursive: true)))
                report.Add(files.Count, bytes);
        }
    }

    private static void PruneFiles(string folder, DateTime cutoff, Func<string, bool> ours, PruneReport report)
    {
        if (!Directory.Exists(folder))
            return;

        foreach (var file in new DirectoryInfo(folder).EnumerateFiles())
        {
            if (!ours(file.Name) || IsLink(file))
                continue;

            // Read again just before deciding: a run that used the clip a moment ago has moved its date.
            file.Refresh();

            if (!file.Exists || file.LastWriteTimeUtc >= cutoff)
                continue;

            var bytes = file.Length;

            if (TryDelete(file.Delete))
                report.Add(1, bytes);
        }
    }

    /// <summary>Every file below a folder, without following a link into another one.</summary>
    private static IEnumerable<FileInfo> Files(DirectoryInfo folder)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            if (IsLink(entry))
                continue;

            if (entry is FileInfo file)
                yield return file;
            else if (entry is DirectoryInfo inner)
                foreach (var found in Files(inner))
                    yield return found;
        }
    }

    /// <summary>Whether anything below a folder is a link, which makes the folder not wholly Cueline's.</summary>
    private static bool HasLink(DirectoryInfo folder)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            if (IsLink(entry))
                return true;

            if (entry is DirectoryInfo inner && HasLink(inner))
                return true;
        }

        return false;
    }

    private static bool IsLink(string path)
        => (Directory.Exists(path) || File.Exists(path)) && IsLink(new DirectoryInfo(path));

    /// <summary>A junction, a symbolic link or any other reparse point.</summary>
    private static bool IsLink(FileSystemInfo entry)
        => entry.Attributes.HasFlag(FileAttributes.ReparsePoint) || entry.LinkTarget is not null;

    /// <summary>
    /// Deletes, or leaves it for next time. Another run holding a file open is no reason to stop
    /// this one; pruning is housekeeping, not part of making the film.
    /// </summary>
    private static bool TryDelete(Action delete)
    {
        try
        {
            delete();

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>What <see cref="Speech.SpeechKey"/> names a clip and its length: a SHA-256 in hex, then who said it.</summary>
    [GeneratedRegex(@"^[0-9a-f]{64}-.+\.[A-Za-z0-9]+$")]
    private static partial Regex ClipName();
}

namespace Cueline.Render;

/// <summary>
/// The files one ffmpeg run reads beside its command line — the chapters, and a filter graph too long
/// for it — deleted when the run is over, whether it worked or not, and also when it never started.
/// </summary>
internal sealed class FfmpegScratch : IDisposable
{
    /// <summary>
    /// How long a filter graph may be and still go on the command line: nearly all a Windows command line
    /// (32,767 characters) holds, because the file it is read from otherwise (<c>-/filter_complex</c>)
    /// needs ffmpeg 7, and Debian and Ubuntu ship 6.
    /// </summary>
    public const int InlineLimit = 30000;

    private readonly string _folder;
    private readonly bool _relative;
    private readonly List<string> _files = [];

    /// <summary>Prepares the files of one run in <paramref name="folder"/>; the system's temporary folder when <c>null</c>.</summary>
    public FfmpegScratch(string? folder)
        : this(folder ?? Path.GetTempPath(), relative: false)
    {
    }

    private FfmpegScratch(string folder, bool relative)
    {
        _folder = folder;
        _relative = relative;
    }

    /// <summary>
    /// Files written in the folder ffmpeg runs in, and named relative to it: a graph that names other
    /// files there keeps a drive letter's colon out of its options.
    /// </summary>
    public static FfmpegScratch In(string workingFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingFolder);

        return new FfmpegScratch(workingFolder, relative: true);
    }

    /// <summary>The arguments that add <paramref name="chapters"/> as an input, from a metadata file.</summary>
    public async Task<IReadOnlyList<string>> ChaptersAsync(
        IReadOnlyList<FilmChapter> chapters, int durationMs, CancellationToken cancellationToken)
        => ["-f", "ffmetadata", "-i", await WriteAsync("chapters", Chapters.Metadata(chapters, durationMs), cancellationToken)];

    /// <summary>
    /// The arguments that hand ffmpeg <paramref name="filters"/>: on the command line, or from a file when
    /// longer than <see cref="InlineLimit"/>.
    /// </summary>
    public async Task<IReadOnlyList<string>> FilterGraphAsync(string filters, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filters);

        return filters.Length > InlineLimit
            ? ["-/filter_complex", await WriteAsync("filters", filters, cancellationToken)]
            : ["-filter_complex", filters];
    }

    /// <summary>Deletes every file written.</summary>
    public void Dispose()
    {
        foreach (var file in _files)
            File.Delete(file);

        _files.Clear();
    }

    private async Task<string> WriteAsync(string kind, string text, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);

        var name = $"cueline-{kind}-{Guid.NewGuid():N}.txt";
        var path = Path.Combine(_folder, name);

        // Remembered before it is written: a write cut short still leaves a file to delete.
        _files.Add(path);
        await File.WriteAllTextAsync(path, text, cancellationToken);

        return _relative ? name : path;
    }
}

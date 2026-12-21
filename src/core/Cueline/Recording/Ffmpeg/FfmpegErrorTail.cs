namespace Cueline;

/// <summary>
/// The last lines ffmpeg wrote to its error stream, kept to say why a recording failed. Read as they
/// come, so a chatty ffmpeg never fills the pipe and stalls. Safe across threads.
/// </summary>
/// <param name="capacity">How many of the last lines are kept.</param>
internal sealed class FfmpegErrorTail(int capacity)
{
    private readonly Queue<string> _lines = new();

    /// <summary>Whether any line was kept.</summary>
    public bool IsEmpty
    {
        get
        {
            lock (_lines)
                return _lines.Count == 0;
        }
    }

    /// <summary>Keeps one line; an empty one is not worth keeping.</summary>
    public void Add(string? line)
    {
        if (string.IsNullOrEmpty(line))
            return;

        lock (_lines)
        {
            _lines.Enqueue(line);

            while (_lines.Count > capacity)
                _lines.Dequeue();
        }
    }

    /// <summary>The kept lines, oldest first, joined with <paramref name="separator"/>.</summary>
    public string Join(string separator)
    {
        lock (_lines)
            return string.Join(separator, _lines);
    }
}

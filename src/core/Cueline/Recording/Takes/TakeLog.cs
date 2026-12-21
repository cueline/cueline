using System.Diagnostics;

namespace Cueline;

/// <summary>
/// A session's takes and its clock, kept the same way by every engine: when the session began, when the
/// open take began and its clapperboard came down, and every take once it closes.
/// </summary>
internal sealed class TakeLog
{
    private readonly List<Take> _takes = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <summary>When the session began. Every time the run writes down is measured from here.</summary>
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;

    /// <summary>Every closed take, in order.</summary>
    public IReadOnlyList<Take> Takes => _takes;

    /// <summary>Where the last closed take's video ended up, or <c>null</c> when nothing was recorded.</summary>
    public string? LastVideo => _takes.Count > 0 ? _takes[^1].VideoPath : null;

    /// <summary>The run clock, in whole milliseconds since the session began.</summary>
    public int NowMs => (int)_clock.ElapsedMilliseconds;

    /// <summary>When the open take began, on the run clock.</summary>
    public int TakeStartedAtMs { get; private set; }

    /// <summary>When the open take's clapperboard came down, or <c>null</c> when it held up none.</summary>
    public int? SlateEndedAtMs { get; set; }

    /// <summary>Notes that a take begins now.</summary>
    public void Begin() => TakeStartedAtMs = NowMs;

    /// <summary>Writes the open take down as closed at <paramref name="closedAtMs"/>.</summary>
    /// <param name="video">Its recording, or <c>null</c>.</param>
    /// <param name="closedAtMs">When it closed, on the run clock.</param>
    /// <param name="intrusions">Windows that came up over a desktop recording, or <c>null</c>.</param>
    /// <param name="frames">When each frame of a lossless recording was taken, or <c>null</c>.</param>
    public void Close(string? video, int closedAtMs, IReadOnlyList<Intrusion>? intrusions = null, RecordedFrames? frames = null)
    {
        _takes.Add(Take.Measured(_takes.Count, video, TakeStartedAtMs, closedAtMs, SlateEndedAtMs, intrusions, frames));
        SlateEndedAtMs = null;
    }

    /// <summary><paramref name="options"/> measured from the moment the session began.</summary>
    public PlayOptions Stamped(PlayOptions? options) => (options ?? new PlayOptions()) with { RecordingStartedAt = StartedAt };
}

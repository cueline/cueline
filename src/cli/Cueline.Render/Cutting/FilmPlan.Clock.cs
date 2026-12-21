namespace Cueline.Render;

internal sealed partial record FilmPlan
{
    /// <summary>
    /// Turns a moment in a recording into the moment it ends up at once the takes are joined and the
    /// cuts taken out. A moment that fell inside a cut has no answer — it is not in the film at all.
    /// </summary>
    private sealed class Clock
    {
        private readonly List<(int Take, int From, int To, int Offset)> _map = [];
        private readonly Dictionary<int, (int AtMs, int Ms)> _clips = [];

        public Clock(IReadOnlyList<FilmSegment> segments, int leadInMs)
        {
            Total = leadInMs;

            foreach (var segment in segments)
            {
                // A clip has no moments of any recording in it, so nothing maps onto it by time —
                // only by the step it stands for.
                if (segment.ClipStep is { } step)
                    _clips[step] = (Total, segment.DurationMs);
                else
                    _map.Add((segment.Take, segment.FromMs, segment.ToMs, Total - segment.FromMs));

                Total += segment.ToMs - segment.FromMs;
            }
        }

        public int Total { get; private set; }

        /// <summary>Every clip step's place in the film, by step number.</summary>
        public IReadOnlyDictionary<int, (int AtMs, int Ms)> Clips => _clips;

        /// <summary>Where a clip step's clip lands in the film and how long it lasts, or <c>null</c> for any other step.</summary>
        public (int AtMs, int Ms)? Clip(int step) => _clips.TryGetValue(step, out var clip) ? clip : null;

        /// <summary>
        /// Where a moment of a take lands in the finished film, or <c>null</c> when it fell inside
        /// a cut and is not in the film at all.
        /// <para>
        /// The take has to be said, not worked out: times restart at zero in every recording, so
        /// a moment looked up without one would happily match a segment of the wrong take.
        /// </para>
        /// </summary>
        public int? At(int take, int sourceMs)
        {
            foreach (var (segmentTake, from, to, offset) in _map)
            {
                if (segmentTake == take && sourceMs >= from && sourceMs < to)
                    return sourceMs + offset;
            }

            return null;
        }
    }
}

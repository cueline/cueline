namespace Cueline;

/// <summary>
/// How many stretches of a story are hurrying through off camera now. Counted rather than flagged, so
/// a part played off camera inside another part does not hand the tempo back early. Safe across threads.
/// </summary>
internal sealed class HurryCount
{
    private int _count;

    /// <summary>Whether any stretch is hurrying.</summary>
    public bool IsHurrying => Volatile.Read(ref _count) > 0;

    /// <summary>Starts one stretch of hurrying, ended by disposing what this returns — once, however often it is disposed.</summary>
    public IDisposable Begin()
    {
        Interlocked.Increment(ref _count);

        return new Stretch(this);
    }

    private sealed class Stretch(HurryCount count) : IDisposable
    {
        private int _over;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _over, 1) == 0)
                Interlocked.Decrement(ref count._count);
        }
    }
}

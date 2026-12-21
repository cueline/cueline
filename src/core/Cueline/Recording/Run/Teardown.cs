using System.Runtime.ExceptionServices;

namespace Cueline;

/// <summary>Two pieces of cleaning up that must both run, and must not hide each other's failure.</summary>
internal static class Teardown
{
    /// <summary>
    /// Runs <paramref name="first"/> and then <paramref name="second"/>, whatever the first did. One
    /// failure is rethrown as it was; two become one <see cref="AggregateException"/>, the first one
    /// first, so neither is lost — the first is usually the one that explains the second.
    /// </summary>
    public static async Task BothAsync(Func<Task> first, Func<Task> second, string bothFailed)
    {
        Exception? failed = null;

        try
        {
            await first();
        }
        catch (Exception ex)
        {
            // Any failure: the second step runs all the same, and this one is rethrown after it.
            failed = ex;
        }

        try
        {
            await second();
        }
        catch (Exception ex) when (failed is not null)
        {
            throw new AggregateException(bothFailed, failed, ex);
        }

        if (failed is not null)
            ExceptionDispatchInfo.Throw(failed);
    }
}

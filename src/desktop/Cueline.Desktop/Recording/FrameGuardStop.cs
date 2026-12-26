namespace Cueline.Desktop;

/// <summary>
/// The frame guard stopping the recording: a window that is not the application's came up over it. The
/// run has already said why, so no failure report is written for it.
/// <para>
/// A mark on a plain <see cref="CuelineException"/> and not a type of its own: the exception reaches the
/// story's test, which can only name a public one.
/// </para>
/// </summary>
internal static class FrameGuardStop
{
    private const string Mark = "Cueline.FrameGuardStop";

    /// <summary>The exception that stops the story.</summary>
    /// <param name="why">Why the guard stopped the run.</param>
    public static CuelineException Because(string why)
    {
        var stopped = new CuelineException(why);

        stopped.Data[Mark] = true;

        return stopped;
    }

    /// <summary>Whether <paramref name="exception"/> is the guard's.</summary>
    public static bool Is(Exception exception) => exception.Data.Contains(Mark);
}

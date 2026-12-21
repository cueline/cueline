using System.Globalization;

namespace Cueline;

/// <summary>
/// A window that came up over a desktop recording, and when.
/// </summary>
/// <param name="At">When it was first seen, from the start of its take.</param>
/// <param name="Window">What the window calls itself, or the program's name when it says nothing.</param>
/// <param name="Process">The program it belongs to, as its file is called — <c>ms-teams.exe</c>.</param>
/// <param name="Notification">Whether it is a Windows notification rather than a program's own window.</param>
/// <param name="TakeIndex">Which take it came up in, from zero.</param>
public sealed record Intrusion(TimeSpan At, string Window, string Process, bool Notification = false, int TakeIndex = 0)
{
    /// <summary>
    /// One sentence naming it, as the run and the render say it:
    /// <c>Window 'Microsoft Teams' (ms-teams.exe) appeared over the recording at 00:12</c>.
    /// </summary>
    public string Describe()
    {
        var what = Notification
            ? $"A notification ('{Window}', {Process})"
            : $"Window '{Window}' ({Process})";

        return $"{what} appeared over the recording at {Clock(At)}{(TakeIndex > 0 ? $" of take {TakeIndex + 1}" : string.Empty)}";
    }

    /// <summary>A moment as minutes and seconds — <c>00:12</c>.</summary>
    /// <param name="at">The moment.</param>
    public static string Clock(TimeSpan at)
        => (at < TimeSpan.Zero ? TimeSpan.Zero : at).ToString(@"mm\:ss", CultureInfo.InvariantCulture);

    /// <summary><see cref="At"/> in whole milliseconds.</summary>
    internal int AtMs => (int)At.TotalMilliseconds;
}

using System.ComponentModel;
using System.Diagnostics;

namespace Cueline;

/// <summary>
/// Starts another program the one way every part of Cueline does: no shell, each argument passed as it is,
/// and a failure to start turned into the caller's own message.
/// </summary>
internal static class ProgramStart
{
    /// <summary>How to start <paramref name="program"/> with <paramref name="arguments"/>, each passed as it is.</summary>
    public static ProcessStartInfo For(string program, IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        var start = new ProcessStartInfo(program) { UseShellExecute = false };

        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        return start;
    }

    /// <summary>
    /// Whether <paramref name="failure"/>, thrown by <see cref="Process.Start(ProcessStartInfo)"/>, means
    /// there is no such program: the one case "not on the PATH" is true for. Another start failure of a
    /// program that is there — a command line too long, say — sends nobody to reinstall it.
    /// </summary>
    public static bool IsMissing(Exception? failure)
        => failure is Win32Exception { NativeErrorCode: ErrorFileNotFound };

    /// <summary>What Windows (and <c>ENOENT</c> elsewhere) says when there is no such file.</summary>
    private const int ErrorFileNotFound = 2;

    /// <summary>Starts it, or says in a <see cref="CuelineException"/> why it could not be.</summary>
    /// <exception cref="CuelineException">The program is missing or could not be started.</exception>
    public static Process Start(ProcessStartInfo start)
    {
        ArgumentNullException.ThrowIfNull(start);

        return Start(
            start,
            ex => ex is null
                ? new CuelineException($"'{start.FileName}' could not be started.")
                : new CuelineException($"'{start.FileName}' could not be started: {ex.Message}"));
    }

    /// <summary>
    /// Starts it, or throws what <paramref name="failure"/> makes of why it could not be: the exception
    /// <see cref="Process.Start(ProcessStartInfo)"/> threw, or <c>null</c> when it started nothing.
    /// </summary>
    /// <param name="start">How to start it.</param>
    /// <param name="failure">The exception to throw instead.</param>
    /// <param name="isStartFailure">
    /// Which exceptions from <see cref="Process.Start(ProcessStartInfo)"/> mean "could not be started";
    /// the rest pass through. A missing program is a <see cref="Win32Exception"/>, the default.
    /// </param>
    public static Process Start(
        ProcessStartInfo start,
        Func<Exception?, Exception> failure,
        Func<Exception, bool>? isStartFailure = null)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(failure);

        isStartFailure ??= static ex => ex is Win32Exception;

        Process? process;

        try
        {
            process = Process.Start(start);
        }
        catch (Exception ex) when (isStartFailure(ex))
        {
            throw failure(ex);
        }

        return process ?? throw failure(null);
    }
}

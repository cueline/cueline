using System.ComponentModel;
using System.Diagnostics;

namespace Cueline;

/// <summary>
/// Starts another program the one way every part of Cueline does: no shell, each argument passed as it is,
/// and a failure to start turned into the caller's own message.
/// </summary>
/// <remarks>
/// On Windows a program named without a folder is found by Cueline itself before it is started: left to
/// Windows, a file of that name in the current folder — often the project's — would run instead.
/// </remarks>
internal static class ProgramStart
{
    /// <summary>Windows PowerShell by its full path.</summary>
    public static string WindowsPowerShell { get; } =
        Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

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
    /// Makes <paramref name="start"/> name the file to run by its full path. Does nothing elsewhere than
    /// on Windows, for a shell start, or when the program is already named with a folder.
    /// </summary>
    /// <exception cref="Win32Exception">
    /// There is no such program: the same "file not found" starting it would have said.
    /// </exception>
    public static void Resolve(ProcessStartInfo start)
    {
        ArgumentNullException.ThrowIfNull(start);

        if (!OperatingSystem.IsWindows() || start.UseShellExecute || !IsBareName(start.FileName))
            return;

        start.FileName = Locate(start.FileName) ?? throw new Win32Exception(ErrorFileNotFound);
    }

    /// <summary>Whether <paramref name="program"/> is a name alone, with no folder or drive to it.</summary>
    public static bool IsBareName(string program)
        => program.Length > 0 && program.AsSpan().IndexOfAny('\\', '/', ':') < 0;

    /// <summary>
    /// The file a bare <paramref name="program"/> means on Windows, or <c>null</c>: the .NET host running
    /// this process for <c>dotnet</c>, Windows' own folder for its shells, otherwise the PATH.
    /// </summary>
    public static string? Locate(string program)
    {
        ArgumentException.ThrowIfNullOrEmpty(program);

        var name = program.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? program[..^4] : program;

        if (name.Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            && Environment.ProcessPath is { } host
            && Path.GetFileName(host).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            return host;

        var own = name.ToUpperInvariant() switch
        {
            "CMD" => Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            "POWERSHELL" => WindowsPowerShell,
            _ => null,
        };

        return own is not null && File.Exists(own)
            ? own
            : Find(program, Environment.GetEnvironmentVariable("PATH"), Environment.GetEnvironmentVariable("PATHEXT"));
    }

    /// <summary>
    /// Looks for <paramref name="program"/> in the folders of <paramref name="path"/> only, never the
    /// current folder; a relative entry is skipped, since it would mean a folder under the current one.
    /// An <c>.exe</c> anywhere on the path wins over a script of the same name, as it does for Windows.
    /// </summary>
    public static string? Find(string program, string? path, string? pathExtensions)
    {
        ArgumentException.ThrowIfNullOrEmpty(program);

        var known = (pathExtensions ?? ".COM;.EXE;.BAT;.CMD")
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.ToLowerInvariant())
            .ToArray();
        var written = Path.GetExtension(program).ToLowerInvariant();

        string[][] passes = written is ".exe" or ".com" || known.Contains(written)
            ? [[string.Empty]]
            : [[".exe", ".com"], [.. known.Except([".exe", ".com"])]];

        var folders = (path ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(f => f.Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .ToArray();

        foreach (var extensions in passes)
        {
            foreach (var folder in folders)
            {
                foreach (var extension in extensions)
                {
                    var candidate = Path.Combine(folder, program + extension);

                    if (File.Exists(candidate))
                        return candidate;
                }
            }
        }

        return null;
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
            Resolve(start);
            process = Process.Start(start);
        }
        catch (Exception ex) when (isStartFailure(ex))
        {
            throw failure(ex);
        }

        return process ?? throw failure(null);
    }
}

using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Cueline.Render;

/// <summary>
/// Runs a program and either gets what it wanted or says clearly what happened. Used for every
/// outside tool the renderer leans on: ffmpeg, ffprobe and a project's own speech engine.
/// </summary>
internal static class ExternalTool
{
    /// <summary>
    /// Runs a program, optionally feeding it text, and returns what it printed. Input goes over standard
    /// input, not as an argument: command lines mangle quotes and non-ASCII prose, differently everywhere.
    /// </summary>
    public static async Task<string> RunAsync(
        string command,
        IReadOnlyList<string> arguments,
        string? input,
        CancellationToken cancellationToken,
        string? workingDirectory = null)
    {
        var start = StartInfo(command, arguments, textOutput: true);

        start.WorkingDirectory = workingDirectory ?? string.Empty;

        using var process = Start(command, start);
        using var stop = StopOnCancel(process, cancellationToken);

        // Read before anything is written: an engine that logs a line on its error stream for every
        // line it reads would otherwise fill that pipe and wait for ever, while this waits for it to
        // take the rest of the text.
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            if (input is not null)
            {
                // UTF-8 with no byte order mark. A mark at the head of the text is read by some engines
                // as a character to pronounce and rejected outright by others.
                await using var writer = new StreamWriter(
                    process.StandardInput.BaseStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

                await writer.WriteAsync(input.AsMemory(), cancellationToken);
            }
            else
            {
                // Closed, not inherited: ffmpeg reads keys from the console it is given, and a tool
                // waiting on a terminal nobody types into never ends.
                process.StandardInput.Close();
            }
        }
        catch (IOException)
        {
            // It stopped reading early — it has failed, and its exit code and its own words say why.
        }

        await process.WaitForExitAsync(cancellationToken);

        await ThrowIfFailedAsync(process, command, error);

        return await output;
    }

    /// <summary>
    /// Runs a program and returns what it printed as bytes: raw pixels read as text would be decoded as
    /// UTF-8 and come back merely looking the right length.
    /// </summary>
    public static async Task<byte[]> RunBytesAsync(
        string command,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        using var process = Start(command, StartInfo(command, arguments, textOutput: false));
        using var stop = StopOnCancel(process, cancellationToken);

        process.StandardInput.Close();

        using var buffer = new MemoryStream();

        // Both streams drained at once. A program that fills the error pipe while nobody is reading
        // it stops there and waits for ever, and this one is asked for pixels a frame at a time.
        var copied = process.StandardOutput.BaseStream.CopyToAsync(buffer, cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);

        await copied;
        await process.WaitForExitAsync(cancellationToken);

        await ThrowIfFailedAsync(process, command, error);

        return buffer.ToArray();
    }

    /// <summary>
    /// Runs a program that prints pictures of <paramref name="frameSize"/> bytes each and hands every
    /// whole one to <paramref name="frame"/> as it comes, so a long film is read without ever holding
    /// more than one picture of it. Returns how many there were.
    /// </summary>
    internal static async Task<int> RunFramesAsync(
        string command,
        IReadOnlyList<string> arguments,
        int frameSize,
        Action<ReadOnlyMemory<byte>> frame,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameSize);

        using var process = Start(command, StartInfo(command, arguments, textOutput: false));
        using var stop = StopOnCancel(process, cancellationToken);

        process.StandardInput.Close();

        // Drained beside the pictures, for the same reason as in RunBytesAsync.
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        var stream = process.StandardOutput.BaseStream;
        var buffer = new byte[frameSize];
        var count = 0;

        try
        {
            while (true)
            {
                var filled = 0;

                while (filled < frameSize)
                {
                    var read = await stream.ReadAsync(buffer.AsMemory(filled), cancellationToken);

                    if (read == 0)
                        break;

                    filled += read;
                }

                if (filled < frameSize)
                    break;

                frame(buffer);
                count++;
            }
        }
        catch
        {
            // A picture nobody will read any more: the program would wait on a full pipe for ever.
            Stop(process);
            throw;
        }

        await process.WaitForExitAsync(cancellationToken);

        await ThrowIfFailedAsync(process, command, error);

        return count;
    }

    /// <summary>
    /// Asks a tool whether it is there at all — by starting it, because searching the PATH by hand misses
    /// shims and wrappers. One that runs and complains about the arguments is there.
    /// </summary>
    public static async Task ProbeAsync(string command)
    {
        using var process = Start(command, StartInfo(command, ["--version"], textOutput: false));

        // It has started, which is all this asks. A tool that ignores --version and waits for text on
        // its input gets none, and one that still has not ended after a while is stopped.
        process.StandardInput.Close();

        _ = process.StandardOutput.ReadToEndAsync();
        _ = process.StandardError.ReadToEndAsync();

        using var patience = new CancellationTokenSource(ProbePatienceMs);

        try
        {
            await process.WaitForExitAsync(patience.Token);
        }
        catch (OperationCanceledException)
        {
            Stop(process);
        }
    }

    /// <summary>How long a tool asked for its version may take before it is stopped.</summary>
    private const int ProbePatienceMs = 10_000;

    /// <summary>
    /// Ends <paramref name="process"/>, and whatever it started, when <paramref name="cancellationToken"/>
    /// fires: giving up waiting for a program does not stop it, and a cancelled render would leave
    /// ffmpeg or a speech engine running and writing.
    /// </summary>
    private static CancellationTokenRegistration StopOnCancel(Process process, CancellationToken cancellationToken)
        => cancellationToken.Register(() => Stop(process));

    /// <summary>Ends a program, and whatever it started, unless it has already ended.</summary>
    internal static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or AggregateException or Win32Exception or NotSupportedException)
        {
            // Gone between the question and the kill, or a part of the tree was already gone.
        }
    }

    /// <summary>
    /// How every outside program is started: all three streams redirected, no shell, its error stream
    /// read as UTF-8 — and its output too when <paramref name="textOutput"/>, never for pixels.
    /// </summary>
    internal static ProcessStartInfo StartInfo(string command, IEnumerable<string> arguments, bool textOutput)
    {
        var start = ProgramStart.For(command, arguments);

        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.StandardErrorEncoding = Encoding.UTF8;

        if (textOutput)
            start.StandardOutputEncoding = Encoding.UTF8;

        return start;
    }

    private static async Task ThrowIfFailedAsync(Process process, string command, Task<string> error)
    {
        if (process.ExitCode != 0)
            throw new RenderException($"'{command}' failed with exit code {process.ExitCode}.{Detail(await error)}");
    }

    // Every start failure is turned into advice, not only a missing program.
    private static Process Start(string command, ProcessStartInfo start)
        => ProgramStart.Start(start, ex => StartFailure(command, start, ex), static _ => true);

    private static RenderException StartFailure(string command, ProcessStartInfo start, Exception? ex)
    {
        if (ex is null)
            return new RenderException($"'{command}' could not be started.");

        if (ex is Win32Exception && !ProgramStart.IsMissing(ex))
        {
            // Found, and still not started. Saying "not on the PATH" here sends people to reinstall
            // a program that is installed; the usual cause is a command line longer than Windows takes.
            var length = start.ArgumentList.Sum(a => a.Length + 3) + command.Length;

            return new RenderException(
                $"'{command}' could not be started ({ex.Message}). Its command line is {length} " +
                "characters long.",
                ex);
        }

        return new RenderException(
            $"'{command}' is not on the PATH. Install it, or point the project configuration at " +
            "it by its full path. Run 'cueline doctor' to see what is missing.",
            ex);
    }

    private static string Detail(string error)
        => string.IsNullOrWhiteSpace(error) ? string.Empty : $" It said: {error.Trim()}";
}

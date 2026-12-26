using System.Diagnostics;
using System.Text;

namespace Cueline.Cli.Installers;

/// <summary>The programs an install of Cueline Voice starts, behind an interface so a test starts none.</summary>
internal interface ICuelineVoiceProcesses
{
    /// <summary>
    /// Runs a program to its end and returns its exit code. <paramref name="input"/>, when given, is one line
    /// piped to it. With <paramref name="output"/> what it prints is written there; without, it has the console.
    /// </summary>
    Task<int> RunAsync(string program, IReadOnlyList<string> arguments, string? input, TextWriter? output);

    /// <summary>Starts a program in its own window and leaves it running; the result gives its exit code once it has ended.</summary>
    Func<int?> Start(string program);
}

/// <summary>The programs on this machine.</summary>
internal sealed class CuelineVoiceProcesses : ICuelineVoiceProcesses
{
    /// <inheritdoc />
    public async Task<int> RunAsync(string program, IReadOnlyList<string> arguments, string? input, TextWriter? output)
    {
        var start = ProgramStart.For(program, arguments);

        if (input is not null)
        {
            start.RedirectStandardInput = true;
            start.StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }

        if (output is not null)
        {
            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            start.StandardOutputEncoding = Encoding.UTF8;
            start.StandardErrorEncoding = Encoding.UTF8;
        }

        using var process = ProgramStart.Start(start);
        var gate = new Lock();

        async Task CopyAsync(StreamReader source)
        {
            while (await source.ReadLineAsync() is { } line)
            {
                lock (gate)
                    output!.WriteLine(line);
            }
        }

        var copies = output is null
            ? Task.CompletedTask
            : Task.WhenAll(CopyAsync(process.StandardOutput), CopyAsync(process.StandardError));

        if (input is not null)
        {
            try
            {
                await process.StandardInput.WriteLineAsync(input);
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // It ended without reading the answer; its exit code says why.
            }
        }

        await copies;
        await process.WaitForExitAsync();

        return process.ExitCode;
    }

    /// <inheritdoc />
    public Func<int?> Start(string program)
    {
        var start = ProgramStart.For(program, []);

        // Through the shell: a window of its own, which outlives this command and its console.
        start.UseShellExecute = true;

        var process = ProgramStart.Start(start);

        return () => process.HasExited ? process.ExitCode : null;
    }
}

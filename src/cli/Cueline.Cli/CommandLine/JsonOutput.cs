using System.Text;

namespace Cueline.Cli;

/// <summary>
/// Where a command's JSON goes: standard output, as UTF-8 whenever a program reads it.
/// <para>
/// The console writes in the console's code page — 852 on a Polish Windows, 437 on an American one —
/// and a document a script reads in that page has every title and sentence outside ASCII mangled
/// (<c>ą</c> written as one byte the reader takes for something else) or lost (<c>·</c> written as
/// <c>?</c>). JSON is UTF-8 by definition, so a document sent to a file or a pipe is written as UTF-8,
/// without a byte-order mark, whatever the console's page. A person reading it at the terminal keeps
/// the console's own writer, which the terminal shows correctly.
/// </para>
/// </summary>
internal static class JsonOutput
{
    /// <summary>UTF-8 without a byte-order mark: what a JSON reader expects.</summary>
    public static Encoding Encoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Runs <paramref name="write"/> with the writer for a JSON document on this process's standard
    /// output, and closes that writer afterwards when it is one of its own — never the console's.
    /// </summary>
    public static int ToStandard(Func<TextWriter, int> write)
    {
        ArgumentNullException.ThrowIfNull(write);

        using var own = Console.IsOutputRedirected ? Utf8(Console.OpenStandardOutput()) : null;

        return write(own ?? Console.Out);
    }

    /// <inheritdoc cref="ToStandard"/>
    public static async Task<int> ToStandardAsync(Func<TextWriter, Task<int>> write)
    {
        ArgumentNullException.ThrowIfNull(write);

        using var own = Console.IsOutputRedirected ? Utf8(Console.OpenStandardOutput()) : null;

        return await write(own ?? Console.Out);
    }

    /// <summary>
    /// The writer for a JSON document: one writing UTF-8 to <paramref name="output"/> when it is
    /// <paramref name="redirected"/>, and <paramref name="console"/> when a person reads it.
    /// </summary>
    /// <param name="redirected">Whether standard output goes to a file or a pipe rather than a terminal.</param>
    /// <param name="output">Opens the stream under standard output.</param>
    /// <param name="console">The console's own writer.</param>
    public static TextWriter For(bool redirected, Func<Stream> output, TextWriter console)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(console);

        return redirected ? Utf8(output()) : console;
    }

    private static StreamWriter Utf8(Stream stream) => new(stream, Encoding) { AutoFlush = true };
}

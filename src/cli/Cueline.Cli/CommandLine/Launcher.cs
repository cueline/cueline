using System.Text;
using System.Text.RegularExpressions;

namespace Cueline.Cli;

/// <summary>
/// How the person started cueline, so the commands a hint names are ones they can type.
/// <para>
/// In a TypeScript project cueline comes from npm (<c>@cueline/cli</c>) and is installed into the
/// project, not onto the PATH: <c>cueline doctor</c> there is "command not found", and the hint has to
/// say <c>npx --no-install cueline doctor</c>: without that switch npx would fetch the unscoped package
/// <c>cueline</c>, which is not this one, in a folder where it is not installed. npx (npm exec) says so itself: it sets <see cref="Variable"/> to
/// <c>exec</c> for what it runs, and the npm launcher hands its environment to the program unchanged.
/// Started any other way — the .NET tool, the standalone program, an npm script — the hints are unchanged.
/// Not a CUELINE_ variable: it is npm's, and no part of the recording contract.
/// </para>
/// </summary>
internal static partial class Launcher
{
    /// <summary>The environment variable npm sets for the command it runs: <c>exec</c> under npx.</summary>
    public const string Variable = "npm_command";

    /// <summary>The value of <see cref="Variable"/> when npx started cueline.</summary>
    public const string Npx = "exec";

    /// <summary>What the person types to run cueline: <c>npx --no-install cueline</c> after npx, otherwise <c>cueline</c>.</summary>
    /// <param name="launcher">The value of <see cref="Variable"/>, or null when it is not set.</param>
    public static string Command(string? launcher)
        => string.Equals(launcher, Npx, StringComparison.Ordinal) ? "npx --no-install cueline" : "cueline";

    /// <summary>
    /// A line with every cueline command in it as the person types it: <c>cueline doctor</c> becomes
    /// <c>npx --no-install cueline doctor</c> after npx. Only the name followed by one of its commands is a command;
    /// <c>cueline.json</c> and "something cueline can install" are left alone, as is a line already saying npx.
    /// </summary>
    /// <param name="text">A line of output.</param>
    /// <param name="launcher">The value of <see cref="Variable"/>, or null when it is not set.</param>
    public static string Typed(string text, string? launcher)
    {
        if (!string.Equals(launcher, Npx, StringComparison.Ordinal) || !text.Contains("cueline ", StringComparison.Ordinal))
            return text;

        var typed = CommandName().Replace(text, "npx --no-install cueline ");

        // A command padded to a column ("  cueline doctor        what ...") keeps its column: the
        // characters "npx --no-install " added come out of the padding, as far as it leaves two spaces.
        return ReferenceEquals(typed, text) ? text : ColumnAfterCommand().Replace(typed, string.Empty, 1);
    }

    /// <summary>
    /// The terminal with its output passed through <see cref="Typed"/>: the same terminal when cueline
    /// was not started by npx.
    /// </summary>
    /// <param name="terminal">The terminal a command writes its hints to.</param>
    /// <param name="launcher">The value of <see cref="Variable"/>, or null when it is not set.</param>
    public static Terminal For(Terminal terminal, string? launcher)
    {
        ArgumentNullException.ThrowIfNull(terminal);

        return string.Equals(launcher, Npx, StringComparison.Ordinal)
            ? new Terminal(terminal.In, new TypedWriter(terminal.Out, launcher), terminal.Interactive)
            : terminal;
    }

    /// <summary>The real console, as <see cref="For"/> makes it for how cueline was started.</summary>
    public static Terminal System => For(Terminal.System, Environment.GetEnvironmentVariable(Variable));

    [GeneratedRegex(@"(?<![\w./@\\-])(?<!npx (?:--no-install )?)cueline (?=(?:init|doctor|render|install|stories|describe|scan|mcp|lexicon|whats-new|voices|speak|cut|shoot|poster|index)\b)")]
    private static partial Regex CommandName();

    [GeneratedRegex(@"(?<=npx --no-install cueline \S.*?) {1,17}(?=  \S)")]
    private static partial Regex ColumnAfterCommand();

    /// <summary>Writes whole strings through <see cref="Typed"/>; single characters as they are.</summary>
    private sealed class TypedWriter(TextWriter inner, string? launcher) : TextWriter
    {
        public override Encoding Encoding => inner.Encoding;

        public override void Write(char value) => inner.Write(value);

        public override void Write(string? value) => inner.Write(value is null ? null : Typed(value, launcher));

        public override void WriteLine(string? value) => inner.WriteLine(value is null ? null : Typed(value, launcher));

        public override void WriteLine() => inner.WriteLine();

        public override void Flush() => inner.Flush();
    }
}

using Cueline.Cli;

namespace Cueline.Tests;

/// <summary>The terminals the init tests answer through: one nobody types into, and one with answers typed ahead.</summary>
internal static class InitTerminal
{
    /// <summary>No one at the keyboard: every question takes its default.</summary>
    public static Terminal Quiet(TextWriter output) => new(new StringReader(string.Empty), output, interactive: false);

    /// <summary>Someone at the keyboard typing <paramref name="answers"/>, one line per question.</summary>
    public static Terminal Keyboard(TextWriter output, string answers) => new(new StringReader(answers), output, interactive: true);
}

using System.Reflection;
using System.Text.RegularExpressions;

using Cueline.Cli;
using Cueline.Cli.Installers;

namespace Cueline.Tests;

public sealed class CommandListTests
{
    /// <summary>
    /// Why: a command that is dispatched but not listed does not know --help, so asking how it works
    /// runs it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_dispatched_command_is_listed_and_every_listed_one_dispatched()
    {
        var listed = (string[])typeof(CommandLine).GetField("Commands", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var source = File.ReadAllText(Path.Combine(SourceTree.Root, "src", "cli", "Cueline.Cli", "CommandLine", "CommandLine.cs"));
        var from = source.IndexOf("return args switch", StringComparison.Ordinal);
        var arms = source[from..source.IndexOf("_ => Usage()", from, StringComparison.Ordinal)];

        var dispatched = Regex.Matches(arms, @"(?m)^\s*\[\s*(?:""(?<name>[^""]+)""|(?<own>Installers\.BrowserStart\.Command))")
            .Concat(Regex.Matches(arms, @"\bor \[""(?<name>[^""]+)"""))
            .Select(m => m.Groups["own"].Success ? BrowserStart.Command : m.Groups["name"].Value)
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(listed.Order(StringComparer.Ordinal), dispatched);
    }
}

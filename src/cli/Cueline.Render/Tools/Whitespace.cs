using System.Text.RegularExpressions;

namespace Cueline.Render;

/// <summary>Text made fit for one line.</summary>
internal static partial class Whitespace
{
    /// <summary>The text on one line: line breaks and runs of spaces become one space, the ends trimmed.</summary>
    public static string Collapse(string text) => Runs().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Runs();
}

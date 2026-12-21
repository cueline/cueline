using System.Text.RegularExpressions;

namespace Cueline.Artifacts;

/// <summary>
/// The words a cue marks for something to happen on: <c>[[at:save|Save]]</c>, or <c>[[at:Save]]</c>
/// for a step's one unnamed word.
/// <para>
/// In the same double brackets, with the same colon and the same bar, as the narrator's other marks
/// (<c>[[lang:en-US|Page Object]]</c>, <c>[[date:mdy|11/12/2026]]</c>): what comes before the bar says
/// something about the words after it, and the words are what is read and shown. Here it is the name
/// the step's <c>.At("save", ...)</c> is registered under.
/// </para>
/// <para>
/// Kept here because both halves read it: the story checks, when it is read, that every marked word
/// has something to do and every <c>.At</c> a word to do it on; the renderer finds when each one is said.
/// </para>
/// </summary>
internal static partial class WordMarks
{
    /// <summary>The kind of bracket, as written before the colon.</summary>
    public const string Kind = "at";

    /// <summary>Whether a cue marks any word at all.</summary>
    public static bool Any(string text) => text.Contains("[[at:", StringComparison.Ordinal);

    /// <summary>Every word a cue marks, in order: the name (empty for an unnamed one) and the words it wraps.</summary>
    public static IReadOnlyList<(string Name, string Words)> Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return Any(text)
            ? [.. Mark().Matches(text).Select(match => Split(match.Groups[1].Value))]
            : [];
    }

    /// <summary>
    /// The name and the words of what is inside <c>[[at:...]]</c>. A bar makes the part before it the
    /// name; without one, the whole of it is the words and the name is empty.
    /// </summary>
    public static (string Name, string Words) Split(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var bar = value.IndexOf('|', StringComparison.Ordinal);

        return bar < 0 ? (string.Empty, value) : (value[..bar].Trim(), value[(bar + 1)..]);
    }

    /// <summary>Whether a name can name a word: letters, digits, hyphens and underscores.</summary>
    public static bool IsName(string name) => Name().IsMatch(name);

    // A pronunciation token may sit inside: [[at:brand|[[app]]]] marks the brand.
    [GeneratedRegex(@"\[\[at:((?:[^\[\]]|\[\[[a-zA-Z0-9_-]+\]\])*)\]\]", RegexOptions.CultureInvariant)]
    private static partial Regex Mark();

    [GeneratedRegex(@"^[\p{L}\p{N}_-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex Name();
}

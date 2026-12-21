namespace Cueline.Artifacts;

/// <summary>
/// What a card Cueline composes itself can show — <c>"card": { "show": ["logo", "title"] }</c> — in the
/// order written.
/// </summary>
internal static class CardFields
{
    /// <summary>The brand's logo, or Cueline's own mark when the brand has none.</summary>
    public const string Logo = "logo";

    /// <summary>The story's number in its line: its <c>Order</c>, two digits at least.</summary>
    public const string Number = "number";

    /// <summary>The film's title, in the language being cut.</summary>
    public const string Title = "title";

    /// <summary>The name of the line the story is in.</summary>
    public const string Line = "line";

    /// <summary>The card's own text, per language: <c>"text": { "en": "example.com" }</c>.</summary>
    public const string Text = "text";

    /// <summary>Every field there is.</summary>
    public static IReadOnlyList<string> All { get; } = [Logo, Number, Title, Line, Text];

    /// <summary>What the title card shows when it does not say: the logo and the title.</summary>
    public static IReadOnlyList<string> OpeningDefault { get; } = [Logo, Title];

    /// <summary>What the end slate shows when it does not say: the logo and its line.</summary>
    public static IReadOnlyList<string> ClosingDefault { get; } = [Logo, Text];

    /// <summary>The fields asked for, checked, or <paramref name="defaults"/> when none were.</summary>
    /// <param name="show">What the card says it shows, or <c>null</c>.</param>
    /// <param name="defaults">What it shows when it does not say.</param>
    /// <param name="key">Where it was written, for the message: <c>look.opening.card.show</c>.</param>
    /// <exception cref="ProjectConfigException">A field there is not, or one written twice.</exception>
    public static IReadOnlyList<string> Check(string[]? show, IReadOnlyList<string> defaults, string key)
    {
        ArgumentNullException.ThrowIfNull(defaults);

        if (show is null)
            return defaults;

        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var field in show)
        {
            if (!All.Contains(field, StringComparer.Ordinal))
            {
                var near = ConfigKeys.Closest(field ?? string.Empty, All);

                throw new ProjectConfigException(
                    $"cueline.json: \"{key}\" names \"{field}\", which a card cannot show" +
                    (near is null ? "" : $" — did you mean \"{near}\"?") +
                    $" It can show {string.Join(", ", All.Select(f => $"\"{f}\""))}.");
            }

            if (!seen.Add(field))
                throw new ProjectConfigException($"cueline.json: \"{key}\" names \"{field}\" twice; a card shows each field once.");
        }

        return show;
    }
}

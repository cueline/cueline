using System.Text.RegularExpressions;

using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// How covered data looks, and what a project covers in every film: <c>"look": { "redact": ... }</c>.
/// <para>
/// Off unless asked for. A project that says nothing injects nothing and its films are exactly what
/// they were — covering is a decision about the data a film was recorded on, not a default.
/// </para>
/// </summary>
/// <param name="Style"><c>"box"</c> — a solid block — or <c>"blur"</c>, which keeps the shape and loses the content.</param>
/// <param name="Color">The block's colour, or the tint over the blur, as <c>#rrggbb</c>.</param>
/// <param name="Selectors">CSS selectors covered in every browser film.</param>
/// <param name="Patterns">Text patterns covered in every browser film: preset names or regular expressions, as JavaScript reads them.</param>
/// <param name="AutomationIds">Controls covered in every desktop film.</param>
public sealed record RedactLook(
    string Style,
    string Color,
    IReadOnlyList<string> Selectors,
    IReadOnlyList<string> Patterns,
    IReadOnlyList<string> AutomationIds)
{
    /// <summary>A solid block.</summary>
    public const string Box = "box";

    /// <summary>A blur, tinted with the colour.</summary>
    public const string Blur = "blur";

    /// <summary>The block's colour when the project does not say.</summary>
    public const string DefaultColor = "#111111";

    /// <summary>How long checking that a pattern is a regular expression may take.</summary>
    private static readonly TimeSpan PatternCheckTimeout = TimeSpan.FromSeconds(1);

    /// <summary>What a story's own <c>.Redact(...)</c> looks like when the project says nothing.</summary>
    public static RedactLook Default { get; } = new(Box, DefaultColor, [], [], []);

    /// <summary>
    /// The patterns a project can name instead of writing them: what data that should not be published
    /// usually looks like. Each is a regular expression JavaScript and .NET read alike.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Presets { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["email"] = @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}",

        // A JSON Web Token, or any unbroken run of 32 or more key-like characters: API keys, session ids.
        ["token"] = @"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+|[A-Za-z0-9_\-]{32,}",
        ["iban"] = @"\b[A-Z]{2}[0-9]{2}(?: ?[A-Z0-9]{4}){2,7}(?: ?[A-Z0-9]{1,4})?\b",
        ["card"] = @"\b(?:[0-9][ \-]?){12,18}[0-9]\b",
    };

    /// <summary>A pattern as the page uses it: a preset's expression, or the pattern itself.</summary>
    public static string Expression(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        return Presets.TryGetValue(pattern.Trim(), out var preset) ? preset : pattern;
    }

    /// <summary>
    /// What the project asked for, checked, or <c>null</c> when it asked for nothing — nothing is then
    /// covered in any film unless a story asks.
    /// </summary>
    /// <exception cref="CuelineException">An unknown style, a colour that is not one, or a pattern that does not compile.</exception>
    internal static RedactLook? From(RedactEntry? entry) => From(entry, null);

    /// <summary>
    /// What the project asked for, checked, with the cover in the brand's colour when <c>"look.redact.color"</c>
    /// does not say (see <see cref="BrandMarks.Cover"/>) — or <c>null</c> when the project asked for nothing
    /// and declares no colour a cover could take.
    /// <para>
    /// A project that covers nothing but declares a brand gets a look that covers nothing either: it only
    /// colours what a story's own <c>.Redact(...)</c> covers.
    /// </para>
    /// </summary>
    /// <param name="entry">The project's <c>look.redact</c>, or <c>null</c>.</param>
    /// <param name="brand">The project's <c>brand</c>, or <c>null</c>.</param>
    /// <exception cref="CuelineException">An unknown style, a colour that is not one, or a pattern that does not compile.</exception>
    internal static RedactLook? From(RedactEntry? entry, BrandEntry? brand)
    {
        var branded = BrandMarks.Cover(brand);

        if (entry is null)
            return branded is null ? null : Default with { Color = branded };

        var style = (entry.Style ?? Box).Trim().ToLowerInvariant();

        if (style is not (Box or Blur))
            throw new CuelineException($"cueline.json: \"look.redact.style\" is \"{entry.Style}\"; it can be \"box\" or \"blur\".");

        foreach (var pattern in entry.Patterns ?? [])
            Check(pattern, "\"look.redact.patterns\" in cueline.json");

        return new RedactLook(
            style,
            Css(entry.ColorGiven ? entry.Color ?? DefaultColor : branded ?? entry.Color ?? DefaultColor),
            Clean(entry.Selectors),
            Clean(entry.Patterns),
            Clean(entry.AutomationIds));
    }

    /// <summary>Whether this covers anything in every film by itself, without a story asking.</summary>
    public bool CoversAnything => Selectors.Count > 0 || Patterns.Count > 0 || AutomationIds.Count > 0;

    /// <summary>
    /// Refuses a pattern that is no regular expression, when the story is read or the project loaded —
    /// not halfway through a recording, where the page would quietly cover nothing.
    /// </summary>
    internal static void Check(string pattern, string where)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            throw new CuelineException($"{where}: a pattern is empty. Name a preset ({string.Join(", ", Presets.Keys)}) or write a regular expression.");

        try
        {
            _ = new Regex(Expression(pattern), RegexOptions.None, PatternCheckTimeout);
        }
        catch (ArgumentException e)
        {
            throw new CuelineException(
                $"{where}: \"{pattern}\" is neither a preset ({string.Join(", ", Presets.Keys)}) nor a regular expression: {e.Message}");
        }
    }

    /// <summary>Reads <c>#rrggbb</c> or <c>#rgb</c> and writes it back as <c>#rrggbb</c>.</summary>
    private static string Css(string color)
    {
        var (r, g, b) = HexColor.Required(color, "look.redact.color");

        return HexColor.Css(r, g, b);
    }

    private static string[] Clean(string[]? values)
        => [.. (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct(StringComparer.Ordinal)];
}

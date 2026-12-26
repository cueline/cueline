using System.Text.Json;

namespace Cueline;

/// <summary>
/// What both browser packages hand <c>redact.js</c>: the project's covers, a step's covers split by
/// kind, and the words for a pattern the page cannot read. The page does the covering; this is only
/// what it is told.
/// </summary>
internal static class PageRedactions
{
    private static readonly JsonSerializerOptions Camel = new(JsonSerializerDefaults.Web);

    /// <summary>Settings as <c>redact.js</c> reads them: JSON with camel-case names.</summary>
    public static string ToJson(object settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return JsonSerializer.Serialize(settings, settings.GetType(), Camel);
    }

    /// <summary>What the project covers in every film: <c>look.redact</c>'s selectors and patterns.</summary>
    public static object ProjectSettings(RedactLook look)
    {
        ArgumentNullException.ThrowIfNull(look);

        return new
        {
            look.Style,
            look.Color,
            look.Selectors,
            Patterns = look.Patterns.Select(RedactLook.Expression).ToArray(),
        };
    }

    /// <summary>
    /// A step's covers, split into what the page finds itself — selectors, text patterns, rectangles —
    /// and the elements the story finds, which the package looks for again while the story plays.
    /// </summary>
    /// <param name="look">How the covers look.</param>
    /// <param name="redactions">What the step asked to cover.</param>
    /// <param name="howToFind">What a story of this package finds an element with, for the message about a desktop redaction ("a locator").</param>
    /// <exception cref="CuelineException">A redaction that belongs to a desktop window.</exception>
    public static (object Settings, IReadOnlyList<Func<object>> Elements) Split(
        RedactLook look, IReadOnlyList<Redaction> redactions, string howToFind)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(redactions);

        var selectors = new List<string>();
        var patterns = new List<string>();
        var areas = new List<RedactArea>();
        var elements = new List<Func<object>>();

        foreach (var redaction in redactions)
        {
            switch (redaction.Kind)
            {
                case RedactionKind.Element:
                    elements.Add(redaction.Find!);
                    break;
                case RedactionKind.Selector:
                    selectors.Add(redaction.Value!);
                    break;
                case RedactionKind.Text:
                    patterns.Add(RedactLook.Expression(redaction.Value!));
                    break;
                case RedactionKind.Area:
                    areas.Add(redaction.Area!.Value);
                    break;
                default:
                    throw new CuelineException(
                        $"A browser story cannot cover a {redaction.Kind}: an AutomationId belongs to a desktop " +
                        $"window. Use {howToFind}, a selector, a text pattern or a rectangle.");
            }
        }

        var settings = new
        {
            look.Style,
            look.Color,
            Selectors = selectors,
            Patterns = patterns,
            Areas = areas.Select(a => new { a.X, a.Y, a.Width, a.Height }).ToArray(),
        };

        return (settings, elements);
    }

    /// <summary>How <c>redact.js</c> names, among the covered places, a frame it covered whole.</summary>
    public const string FramePrefix = "frame:";

    /// <summary>
    /// The warning for every frame <c>redact.js</c> covered whole: one sandboxed without scripts, where
    /// nothing inside can be covered. The same words as the TypeScript package's.
    /// </summary>
    /// <param name="places">The covered places, as the page named them.</param>
    public static IReadOnlyList<string> FrameWarnings(IEnumerable<string> places)
        => [.. places
            .Where(p => p.StartsWith(FramePrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(p => $"the frame {p[FramePrefix.Length..]} is sandboxed without \"allow-scripts\", so nothing inside it " +
                "could be covered: it was covered whole. Check the film before publishing it.")];

    /// <summary>
    /// The failure for patterns .NET read and JavaScript cannot: one the page cannot read would cover
    /// nothing, without a word.
    /// </summary>
    /// <param name="refused">The patterns the page refused.</param>
    public static CuelineException Unreadable(IEnumerable<object> refused)
        => new(
            $"The page cannot read the redaction pattern(s) {string.Join(", ", refused.Select(r => $"\"{r}\""))}: they are " +
            "regular expressions .NET accepts and JavaScript does not (an inline flag such as (?i), say). Write them " +
            "in the syntax both share.");
}

using System.Globalization;
using System.Text.Json.Nodes;

namespace Cueline.Artifacts;

/// <summary>
/// The <c>{number}</c> of each story in its line: where it stands among the stories of that line
/// ordered by <c>[CuelineStory(Order = ...)]</c> — 1, 2, 3 … — padded with zeros, two digits at
/// least and more once a line has a hundred numbered stories, so the films sort as they are watched:
/// <c>01</c>, <c>02</c> … <c>15</c>. An Order of 130 on the fifteenth story still makes <c>15</c>.
/// <para>
/// Each line is counted on its own. A story with no order (0, or below) has no number; two stories
/// with the same order stand by slug. Everything that names films by number — the cut,
/// <c>cueline describe</c> — asks here, so they all count alike.
/// </para>
/// </summary>
internal static class StoryNumbering
{
    /// <summary>The fewest digits a number is written with.</summary>
    public const int MinimumWidth = 2;

    /// <summary>
    /// Every story's number in one line, by slug — its position among the line's numbered stories,
    /// ordered by Order and then by slug; an empty string for a story with none.
    /// </summary>
    /// <param name="stories">The stories of one line, each with its order.</param>
    public static IReadOnlyDictionary<string, string> ByPosition(IEnumerable<(string Slug, int Order)> stories)
    {
        ArgumentNullException.ThrowIfNull(stories);

        var listed = stories.ToList();
        var numbered = listed
            .Where(s => s.Order > 0)
            .OrderBy(s => s.Order)
            .ThenBy(s => s.Slug, StringComparer.Ordinal)
            .ToList();
        var width = WidthFor([numbered.Count]);
        var numbers = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (slug, _) in listed)
            numbers[slug] = string.Empty;

        for (var at = 0; at < numbered.Count; at++)
            numbers[numbered[at].Slug] = Format(at + 1, width);

        return numbers;
    }

    /// <summary>
    /// Every story's number, by slug, each counted within its own line: the line it names, or the
    /// line marked <c>"default": true</c> when it names none (see <see cref="FilmLines"/>).
    /// </summary>
    /// <param name="stories">Every story of the project, as its tests list them or its assembly is read.</param>
    /// <param name="lines">The project's <c>"lines"</c>.</param>
    public static IReadOnlyDictionary<string, string> InLines(
        IEnumerable<StoryEntry> stories, IReadOnlyDictionary<string, JsonObject> lines)
    {
        ArgumentNullException.ThrowIfNull(stories);
        ArgumentNullException.ThrowIfNull(lines);

        var fallback = FilmLines.Default(lines) ?? string.Empty;
        var numbers = new Dictionary<string, string>(StringComparer.Ordinal);

        // A line that does not exist is not refused here: the story's own cut says so, with its name.
        foreach (var line in stories.GroupBy(s => string.IsNullOrWhiteSpace(s.Line) ? fallback : s.Line, StringComparer.Ordinal))
        {
            foreach (var (slug, number) in ByPosition(line.Select(s => (s.Slug, s.Order ?? 0))))
                numbers[slug] = number;
        }

        return numbers;
    }

    /// <summary>One story's number in its line; empty when it has none or is not among <paramref name="stories"/>.</summary>
    /// <param name="slug">The story.</param>
    /// <param name="stories">Every story of the project.</param>
    /// <param name="lines">The project's <c>"lines"</c>.</param>
    public static string Of(string slug, IEnumerable<StoryEntry> stories, IReadOnlyDictionary<string, JsonObject> lines)
        => InLines(stories, lines).GetValueOrDefault(slug, string.Empty);

    /// <summary>How many digits numbers up to the largest of <paramref name="orders"/> are written with.</summary>
    public static int WidthFor(IEnumerable<int> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);

        var largest = orders.Where(o => o > 0).DefaultIfEmpty(0).Max();

        return Math.Max(MinimumWidth, largest.ToString(CultureInfo.InvariantCulture).Length);
    }

    /// <summary>One number, written <paramref name="width"/> digits wide; empty for 0 or below.</summary>
    public static string Format(int order, int width)
        => order > 0 ? order.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0') : string.Empty;
}

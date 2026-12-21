using System.Globalization;
using System.Net;
using System.Text;

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// The "What we will see" slate: the chapters still to come, each with its length, worked out from the
/// plan of the film it opens.
/// <para>
/// <b>Why from the plan.</b> A chapter's length is only known once every sentence has been measured
/// and the recording made — which is exactly what the plan is. Drawing the slate from it, after
/// planning and before the one encode, is what lets the slate carry true lengths without a second
/// render to find them out. The slate's own length is known before planning (what the story asked
/// for, or its narration), so drawing it afterwards moves nothing the plan placed.
/// </para>
/// </summary>
internal static class Agenda
{
    /// <summary>
    /// The heading in the languages Cueline knows one for. Any other language reads
    /// <c>look.agenda.heading</c>, and failing that the English one.
    /// </summary>
    public static IReadOnlyDictionary<string, string> DefaultHeadings { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["en"] = "What we will see",
        ["pl"] = "Co zobaczymy",
    };

    /// <summary>
    /// The heading of a "What's new" film's slate, with <c>{version}</c> for the release, in the
    /// languages Cueline knows one for.
    /// </summary>
    public static IReadOnlyDictionary<string, string> DefaultWhatsNewHeadings { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["en"] = "What's new in {version}",
        ["pl"] = "Nowości w wersji {version}",
    };

    /// <summary>
    /// The chapters one agenda lists: every chapter that starts after the agenda's step, each lasting
    /// until the next chapter of the film begins — or, for the last, until <paramref name="endMs"/>.
    /// </summary>
    /// <param name="plan">The film's plan.</param>
    /// <param name="steps">The story, with titles as the viewer reads them.</param>
    /// <param name="language">The film's language.</param>
    /// <param name="agendaStep">The agenda's own step number; its own chapter, if it opens one, is not listed.</param>
    /// <param name="endMs">Where the last chapter ends: the film's end, before any end slate.</param>
    public static IReadOnlyList<AgendaItem> For(FilmPlan plan, StepsDocument steps, string language, int agendaStep, int endMs)
    {
        var starts = Chapters.Starts(plan, steps, language);
        var items = new List<AgendaItem>();

        for (var i = 0; i < starts.Count; i++)
        {
            if (starts[i].Step <= agendaStep)
                continue;

            var end = i + 1 < starts.Count ? starts[i + 1].StartMs : endMs;

            items.Add(new AgendaItem(starts[i].Title, Math.Max(0, end - starts[i].StartMs)));
        }

        return items;
    }

    /// <summary>
    /// How long a chapter lasts as the slate says it: seconds under a minute, whole minutes after —
    /// <c>45 s</c>, <c>3 min</c>. Written with the SI symbols, which read the same in every language
    /// the slate can be in; never <c>0</c>, because a chapter that is listed is there.
    /// </summary>
    public static string Length(int ms)
    {
        if (ms < 59_500)
            return $"{Math.Max(1, (int)Math.Round(ms / 1000.0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture)} s";

        return $"{Math.Max(1, (int)Math.Round(ms / 60_000.0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture)} min";
    }

    /// <summary>
    /// The heading for one language: the project's own, else Cueline's, else the English one.
    /// </summary>
    public static string Heading(IReadOnlyDictionary<string, string>? configured, IReadOnlyDictionary<string, string> defaults, string language)
        => configured is not null && configured.TryGetValue(language, out var own) && !string.IsNullOrWhiteSpace(own)
            ? own.Trim()
            : defaults.TryGetValue(language, out var known)
                ? known
                : configured is not null && configured.TryGetValue("en", out var english) && !string.IsNullOrWhiteSpace(english)
                    ? english.Trim()
                    : defaults["en"];

    /// <summary>
    /// Fills a slate's page: <c>{heading}</c>, <c>{items}</c> (the rows, as HTML), <c>{title}</c> and
    /// <c>{language}</c>. Every word is escaped — titles are prose, and prose has ampersands.
    /// </summary>
    public static string Page(string template, string heading, IReadOnlyList<AgendaItem> items, string title, string language)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(items);

        var rows = new StringBuilder();

        for (var i = 0; i < items.Count; i++)
        {
            rows.Append("<li style=\"--i:").Append(i.ToString(CultureInfo.InvariantCulture)).Append("\">")
                .Append("<span class=\"n\">").Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append("</span>")
                .Append("<span class=\"t\">").Append(WebUtility.HtmlEncode(items[i].Title)).Append("</span>")
                .Append("<span class=\"d\">").Append(WebUtility.HtmlEncode(Length(items[i].Ms))).Append("</span>")
                .Append("</li>\n");
        }

        return template
            .Replace("{heading}", WebUtility.HtmlEncode(heading), StringComparison.Ordinal)
            .Replace("{items}", rows.ToString(), StringComparison.Ordinal)
            .Replace("{title}", WebUtility.HtmlEncode(title), StringComparison.Ordinal)
            .Replace("{language}", WebUtility.HtmlEncode(language), StringComparison.Ordinal);
    }
}

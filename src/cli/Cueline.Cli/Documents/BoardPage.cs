using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;

using Cueline.Artifacts;

namespace Cueline.Cli.Documents;

/// <summary>
/// The page Cueline draws for one board of a <see cref="DocumentFilm"/>: the heading, then the points
/// one by one, in the project's brand colours and fonts.
/// <para>
/// Made to record smoothly (docs/agent-guide/02-scenes-and-animations.md): only <c>opacity</c> and
/// <c>transform</c> move, every time is a multiple of 200 ms — whole frames at 25, 30 and 50 frames a
/// second — and the page loads nothing, so the first frame already has everything it will show.
/// </para>
/// </summary>
internal static class BoardPage
{
    /// <summary>When the heading has arrived and the first point starts, in milliseconds.</summary>
    internal const int FirstPointMs = 600;

    /// <summary>How long after one point the next starts, in milliseconds.</summary>
    internal const int BetweenPointsMs = 800;

    /// <summary>How long one thing takes to arrive, in milliseconds.</summary>
    internal const int ArriveMs = 400;

    /// <summary>How long a board is filmed: until its last point has arrived, and a second more to read it.</summary>
    public static double Seconds(int points)
        => (FirstPointMs + (Math.Max(points, 1) - 1) * BetweenPointsMs + ArriveMs + 1000) / 1000.0;

    /// <summary>The page.</summary>
    /// <param name="title">The film's title, written small above a board's heading, or as the heading of the opening board.</param>
    /// <param name="section">The board.</param>
    /// <param name="brand">The project's brand: its colours and fonts, each falling back to Cueline's own.</param>
    /// <param name="language">The language the board is in, for the page's <c>lang</c>.</param>
    public static string Html(string title, DocumentSection section, BrandEntry brand, string language)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(brand);

        static string E(string text) => HtmlEncoder.Default.Encode(text);

        var colors = brand.Colors;
        var opening = section.Heading is null;
        var points = new StringBuilder();

        for (var i = 0; i < section.Points.Count; i++)
        {
            var at = (FirstPointMs + i * BetweenPointsMs).ToString(CultureInfo.InvariantCulture);
            points.Append(CultureInfo.InvariantCulture, $"<li style=\"animation-delay:{at}ms\"><span class=\"dot\"></span>{E(section.Points[i])}</li>");
        }

        return $$"""
            <!DOCTYPE html>
            <html lang="{{E(language)}}"><head><meta charset="utf-8"><title>{{E(section.Heading ?? title)}}</title>
            <style>
            * { box-sizing: border-box; margin: 0; padding: 0; }
            html, body { width: 100%; height: 100%; }
            body {
              background: {{colors.Background ?? "#10151f"}}; color: {{colors.Text ?? "#f5f7fa"}};
              font-family: {{brand.Fonts.Body ?? "system-ui, 'Segoe UI', sans-serif"}};
              display: flex; flex-direction: column; justify-content: center; padding: 0 9vw;
            }
            .film { color: {{colors.Muted ?? "#9aa4b2"}}; font-size: 2.2vw; letter-spacing: .04em; margin-bottom: 1.6vw; }
            h1 {
              font-family: {{brand.Fonts.Heading ?? "inherit"}}; font-size: {{(opening ? "5.6vw" : "4.4vw")}}; line-height: 1.15;
              border-left: .7vw solid {{colors.Accent ?? "#3b82f6"}}; padding-left: 2vw;
            }
            ul { list-style: none; margin-top: 3.2vw; }
            li { font-size: 2.9vw; line-height: 1.35; margin: 1.3vw 0; display: flex; align-items: baseline; gap: 1.6vw; }
            .dot { flex: none; width: 1.1vw; height: 1.1vw; border-radius: 50%; background: {{colors.Accent ?? "#3b82f6"}}; transform: translateY(-.25vw); }
            h1, .film, li { opacity: 0; animation: arrive {{ArriveMs}}ms ease-out forwards; }
            @keyframes arrive { from { opacity: 0; transform: translateY(2vw); } to { opacity: 1; transform: none; } }
            </style></head>
            <body>
            {{(opening ? string.Empty : $"<p class=\"film\">{E(title)}</p>")}}
            <h1>{{E(section.Heading ?? title)}}</h1>
            {{(section.Points.Count > 0 ? $"<ul>{points}</ul>" : string.Empty)}}
            </body></html>
            """;
    }
}

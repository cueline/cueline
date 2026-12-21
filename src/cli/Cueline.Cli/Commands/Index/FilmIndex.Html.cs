using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json.Nodes;

using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

internal static partial class FilmIndex
{
    /// <summary>
    /// Whatever goes into the page's <c>&lt;head&gt;</c> after Cueline's own style: the project's
    /// brand — its colours and fonts as the <c>--cueline-*</c> variables the page is styled with, its
    /// logo as <c>--cueline-logo</c>, and its own style sheet last, linked relative to the page. A
    /// project without <c>"brand"</c> gets Cueline's own, as every other page it draws.
    /// </summary>
    /// <param name="config">The project's settings.</param>
    /// <param name="root">The project's root, which the brand's files are relative to.</param>
    /// <param name="pageFolder">The folder the page is written into, for links relative to it.</param>
    internal static string BrandHead(ProjectConfig config, string root, string pageFolder)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(pageFolder);

        return BrandStyle.From(config.Brand, ProjectPaths.For(root, config)).Head(pageFolder);
    }

    private static JsonObject Texts(IReadOnlyDictionary<string, string>? texts)
    {
        var written = new JsonObject();

        foreach (var (key, value) in texts ?? new Dictionary<string, string>())
        {
            if (!string.IsNullOrWhiteSpace(value))
                written[key] = value;
        }

        return written;
    }

    private static JsonObject Texts(JsonNode? texts)
    {
        var written = new JsonObject();

        if (texts is JsonObject map)
        {
            foreach (var (key, value) in map)
            {
                if (value is JsonValue text && text.TryGetValue<string>(out var said) && !string.IsNullOrWhiteSpace(said))
                    written[key] = said;
            }
        }

        return written;
    }

    private static JsonNode? Child(JsonObject node, string name)
        => node.FirstOrDefault(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>The page itself: Cueline's style, then <paramref name="head"/> (see <see cref="BrandHead"/>), the data and the script that draws it.</summary>
    /// <param name="page">What the page shows.</param>
    /// <param name="head">More for the <c>&lt;head&gt;</c>, after Cueline's own style.</param>
    internal static string Html(IndexPage page, string head)
    {
        ArgumentNullException.ThrowIfNull(page);

        var html = new StringBuilder();

        html.Append("<!DOCTYPE html>\n<html lang=\"").Append(HtmlEncoder.Default.Encode(page.Language)).Append("\">\n<head>\n")
            .Append("<meta charset=\"utf-8\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<meta name=\"generator\" content=\"Cueline\">\n")
            .Append("<title>").Append(HtmlEncoder.Default.Encode(page.Title)).Append("</title>\n")
            .Append("<style>\n").Append(IndexAssets.Css).Append("</style>\n");

        if (!string.IsNullOrEmpty(head))
            html.Append(head).Append('\n');

        html.Append("</head>\n<body class=\"").Append(BodyClass).Append("\">\n")
            .Append(IndexAssets.Body)
            .Append("<script type=\"application/json\" id=\"").Append(DataElementId).Append("\">")
            .Append(page.Data.ToJsonString(Embedding))
            .Append("</script>\n<script>\n").Append(IndexAssets.Script).Append("</script>\n</body>\n</html>\n");

        return html.ToString();
    }
}

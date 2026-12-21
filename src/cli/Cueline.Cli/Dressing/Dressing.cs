using System.Net;
using System.Reflection;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

/// <summary>
/// The things a film carries that no application drew: the card at its head and the mark in its
/// corner.
/// <para>
/// Both are the same job. A page of HTML with a few words replaced in it, photographed once per
/// language, and handed to the cutter as a picture. Written as HTML rather than drawn by ffmpeg,
/// which cannot set type without a build that has freetype and a font found by an absolute path —
/// and an absolute path is one machine's.
/// </para>
/// <para>
/// <b>Once per language, and that is the point.</b> A card or a legal notice shown inside the
/// recording would carry whatever language that recording was made in, which is right for a story
/// filmed once per language and wrong for one recording dubbed into several: every film but the
/// first would open with the wrong title.
/// </para>
/// </summary>
internal static partial class Dressing
{
    /// <summary>
    /// What a card can say, in one language: everything <see cref="CardFields"/> names, and what a
    /// project's own page may ask for besides.
    /// </summary>
    /// <param name="Title">The film's title.</param>
    /// <param name="Slug">The story it was made from.</param>
    /// <param name="Language">The film's language.</param>
    /// <param name="Number">The story's number in its line, or empty for none.</param>
    /// <param name="Line">The line the story is in, or <c>null</c>.</param>
    /// <param name="Text">The card's own text, already filled, or <c>null</c>.</param>
    internal sealed record CardWords(string Title, string Slug, string Language, string Number = "", string? Line = null, string? Text = null);

    /// <summary>Where the cards are kept, inside a story's own folder.</summary>
    internal const string BumperFolder = "bumper";

    /// <summary>And the marks.</summary>
    internal const string WatermarkFolder = "watermark";

    /// <summary>The page a card or slate is photographed from: the project's own, one composed from the brand, or Cueline's template.</summary>
    private static async Task<string> CardPageAsync(string? page, IReadOnlyList<string>? show, CardWords words, BrandStyle brand, string template)
        => page is not null ? await File.ReadAllTextAsync(page)
            : show is not null ? Card(show, words, brand)
            : Template(template);

    /// <summary>
    /// The card at the head of the film, for one language: the project's own page, the card Cueline
    /// has always drawn, or — with <paramref name="show"/> — one Cueline composes from the brand.
    /// </summary>
    /// <param name="page">A project's own page, or <c>null</c>.</param>
    /// <param name="show">The fields of a composed card, or <c>null</c> for the card Cueline has always drawn.</param>
    /// <param name="words">What the card says.</param>
    /// <param name="brand">The project's brand.</param>
    /// <param name="into">The story's folder.</param>
    /// <param name="width">The film's width.</param>
    /// <param name="height">The film's height.</param>
    internal static async Task<string> BumperAsync(
        string? page, IReadOnlyList<string>? show, CardWords words, BrandStyle brand, string into, int width, int height)
    {
        var html = await CardPageAsync(page, show, words, brand, "bumper.html");

        return await ShootAsync(
            Fill(html, words, notice: null),
            brand,
            Path.Combine(into, BumperFolder),
            words.Language,
            width,
            height,
            // The whole viewport: a title card is the picture, not something laid over it.
            selector: null,
            transparent: false);
    }

    /// <summary>
    /// The mark in the corner, for one language.
    /// <para>
    /// Clipped to the mark itself and photographed without the page's backdrop. Without the first
    /// it arrives with transparent margin and sits away from the corner it was asked for; without
    /// the second it arrives fully opaque and lands on the film as a white slab.
    /// </para>
    /// </summary>
    internal static async Task<string> WatermarkAsync(
        string? page, string title, string? notice, string language, string into, int width, int height, BrandStyle? brand = null, string? style = null)
    {
        var html = page is null ? Template("watermark.html") : await File.ReadAllTextAsync(page);

        // The project's own settings for Cueline's mark, after the brand's sheet so they win.
        if (page is null && !string.IsNullOrEmpty(style))
        {
            var at = html.IndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            var sheet = $"<style>{style}</style>";
            html = at < 0 ? html + sheet : html.Insert(at, sheet);
        }

        return await ShootAsync(
            Fill(html, new CardWords(title, string.Empty, language), notice),
            brand ?? BrandStyle.Default,
            Path.Combine(into, WatermarkFolder),
            language,
            width,
            height,
            selector: ".mark",
            transparent: true);
    }

    /// <summary>
    /// What a project's watermark settings add to Cueline's own mark: the plate, the type, and the
    /// side the text lines up on. Empty when nothing is set and the mark sits on the right, where it
    /// always has, so a project that says nothing gets the same picture as before.
    /// </summary>
    internal static string WatermarkStyle(WatermarkEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var mark = new List<string>();
        var title = new List<string>();
        var notice = new List<string>();

        var align = Cueline.Render.WatermarkPositions.TextAlign(entry.Position);
        if (align != "right")
            mark.Add($"text-align: {align};");

        if (entry.Background is { } background)
        {
            if (string.Equals(background.Trim(), "none", StringComparison.OrdinalIgnoreCase)
                || string.Equals(background.Trim(), "transparent", StringComparison.OrdinalIgnoreCase))
                mark.Add("background: transparent; padding: 0;");
            else
                mark.Add($"background: {Css(background, "look.watermark.background")};");
        }

        if (entry.Font is { } font)
        {
            if (font.Family is { } family)
                mark.Add($"font-family: {Css(family, "look.watermark.font.family")};");
            if (font.Color is { } color)
                mark.Add($"color: {Css(color, "look.watermark.font.color")};");
            if (font.Weight is { } weight)
                title.Add($"font-weight: {Css(weight, "look.watermark.font.weight")};");
            if (font.SizePx is { } size)
            {
                if (size <= 0)
                    throw new CuelineException($"\"look.watermark.font.sizePx\" is {size}; it has to be more than 0.");

                title.Add($"font-size: {size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}px;");
                notice.Add($"font-size: {(size * 0.75).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}px;");
            }
        }

        var css = new System.Text.StringBuilder();
        const string scope = "html body.cueline-watermark";

        if (mark.Count > 0)
            css.Append(scope).Append(" .mark { ").AppendJoin(' ', mark).Append(" }\n");
        if (title.Count > 0)
            css.Append(scope).Append(" .title { ").AppendJoin(' ', title).Append(" }\n");
        if (notice.Count > 0)
            css.Append(scope).Append(" .notice { ").AppendJoin(' ', notice).Append(" }\n");

        return css.ToString();
    }

    /// <summary>A value written into a style sheet, refused when it could end the rule it sits in.</summary>
    private static string Css(string value, string key)
    {
        if (value.IndexOfAny(['{', '}', ';', '<', '>']) >= 0)
            throw new CuelineException($"\"{key}\" is \"{value}\", which is not a CSS value: it holds one of {{ }} ; < >.");

        return value.Trim();
    }

    /// <summary>And the end slates.</summary>
    internal const string OutroFolder = "outro";

    /// <summary>
    /// The slate at the end of the film, for one language: the project's own page, the slate Cueline
    /// has always drawn, or — with <paramref name="show"/> — one Cueline composes from the brand.
    /// </summary>
    /// <param name="page">A project's own page, or <c>null</c>.</param>
    /// <param name="show">The fields of a composed slate, or <c>null</c> for the slate Cueline has always drawn.</param>
    /// <param name="words">What the slate says; its <see cref="CardWords.Text"/> is the line, already filled.</param>
    /// <param name="brand">The project's brand.</param>
    /// <param name="into">The story's folder.</param>
    /// <param name="width">The film's width.</param>
    /// <param name="height">The film's height.</param>
    internal static async Task<string> OutroAsync(
        string? page, IReadOnlyList<string>? show, CardWords words, BrandStyle brand, string into, int width, int height)
    {
        var html = await CardPageAsync(page, show, words, brand, "outro.html");

        return await ShootAsync(
            Fill(html, words, notice: null), brand, Path.Combine(into, OutroFolder), words.Language, width, height, selector: null, transparent: false);
    }

    /// <summary>
    /// A card's text with the story's own words put into it: <c>{title}</c> and <c>{slug}</c>. Filled
    /// before the page is, and escaped with everything else.
    /// </summary>
    internal static string? TextFor(string? text, string title, string slug)
        => text is null
            ? null
            : Placeholder().Replace(text, found => found.Groups[1].Value switch
            {
                "title" => title,
                "slug" => slug,
                _ => found.Value,
            });

    /// <summary>
    /// Cueline's own mark, the one on the product site, drawn on a card when the brand has no logo of
    /// its own: inline, so there is no file to lose.
    /// </summary>
    internal const string CuelineMark =
        "<svg aria-hidden=\"true\" viewBox=\"153 348 288 324\" xmlns=\"http://www.w3.org/2000/svg\"><rect x=\"153\" y=\"348\" width=\"47\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"153\" y=\"385.5\" width=\"75\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"153\" y=\"423\" width=\"75\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"153\" y=\"460.5\" width=\"75\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"153\" y=\"498\" width=\"75\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"153\" y=\"535.5\" width=\"75\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"153\" y=\"573\" width=\"75\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"153\" y=\"610.5\" width=\"75\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"153\" y=\"648\" width=\"47\" height=\"24\" rx=\"12\" fill=\"#6D28D9\"/><rect x=\"239\" y=\"385\" width=\"24\" height=\"252\" rx=\"12\" fill=\"#7C3AED\"/><rect x=\"275\" y=\"406\" width=\"24\" height=\"210\" rx=\"12\" fill=\"#8B5CF6\"/><rect x=\"310\" y=\"426\" width=\"24\" height=\"170\" rx=\"12\" fill=\"#9B7BF8\"/><rect x=\"345\" y=\"446\" width=\"24\" height=\"130\" rx=\"12\" fill=\"#A78BFA\"/><rect x=\"381\" y=\"467\" width=\"24\" height=\"88\" rx=\"12\" fill=\"#F472B6\"/><rect x=\"417\" y=\"487\" width=\"24\" height=\"48\" rx=\"12\" fill=\"#F472B6\"/></svg>";

    /// <summary>
    /// A card Cueline composes from the brand: <c>card.html</c> with the fields asked for, in order. A
    /// field with nothing to say — no number, no line, no text in this language — is left out rather
    /// than drawn empty.
    /// </summary>
    internal static string Card(IReadOnlyList<string> show, CardWords words, BrandStyle brand)
    {
        var fields = new System.Text.StringBuilder();
        var titled = show.Contains(CardFields.Title);

        foreach (var field in show)
        {
            switch (field)
            {
                case CardFields.Logo when brand.Logo is not null:
                    fields.Append("    <div class=\"logo\" role=\"img\" aria-label=\"")
                        .Append(WebUtility.HtmlEncode(brand.Name ?? string.Empty)).Append("\"></div>\n");
                    break;
                case CardFields.Logo:
                    fields.Append("    <div class=\"board\" role=\"img\" aria-label=\"Cueline\">").Append(CuelineMark).Append("</div>\n");
                    break;
                case CardFields.Number when !string.IsNullOrEmpty(words.Number):
                    fields.Append("    <p class=\"number\">").Append(WebUtility.HtmlEncode(words.Number)).Append("</p>\n");
                    break;
                case CardFields.Line when !string.IsNullOrWhiteSpace(words.Line):
                    fields.Append("    <p class=\"line\">").Append(WebUtility.HtmlEncode(words.Line)).Append("</p>\n");
                    break;
                case CardFields.Title:
                    fields.Append("    <h1 class=\"title\">").Append(WebUtility.HtmlEncode(words.Title)).Append("</h1>\n");
                    break;
                case CardFields.Text when !string.IsNullOrWhiteSpace(words.Text):
                    var tag = titled ? "p" : "h1";
                    fields.Append("    <").Append(tag).Append(" class=\"text\">").Append(WebUtility.HtmlEncode(words.Text))
                        .Append("</").Append(tag).Append(">\n");
                    break;
            }
        }

        // Escaped here and not filled again: the page's other placeholders are filled after this, and
        // a title that happens to read "{slug}" is a title, so the fields are escaped once, as text.
        return Template("card.html").Replace("{fields}", fields.ToString().Replace("{", "&#123;", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    /// <summary>
    /// A page with the card's words put into it: <c>{title}</c>, <c>{text}</c>, <c>{slug}</c>,
    /// <c>{number}</c>, <c>{line}</c>, <c>{notice}</c> and <c>{language}</c>.
    /// <para>
    /// Escaped, because these are prose and prose contains ampersands. Unescaped, "Bed &amp; board" is
    /// an undefined entity and the line comes out truncated at the ampersand.
    /// </para>
    /// <para>
    /// In one pass: what is put in is never read again, so a title that reads "{slug}" stays a title.
    /// </para>
    /// </summary>
    internal static string Fill(string html, CardWords words, string? notice)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["text"] = words.Text ?? string.Empty,
            ["title"] = words.Title,
            ["slug"] = words.Slug,
            ["number"] = words.Number,
            ["line"] = words.Line ?? string.Empty,
            ["notice"] = notice ?? string.Empty,
            ["language"] = words.Language,
        };

        return Placeholder().Replace(html, found => WebUtility.HtmlEncode(values[found.Groups[1].Value]));
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"\{(title|language|slug|number|line|text|notice)\}", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex Placeholder();

    /// <summary>Writes a filled page out with the brand's style sheet in it, and photographs it.</summary>
    private static async Task<string> ShootAsync(
        string filled,
        BrandStyle brand,
        string folder,
        string language,
        int width,
        int height,
        string? selector,
        bool transparent)
    {
        filled = brand.Apply(filled, folder);

        var source = Path.Combine(folder, $"{language}.html");
        var picture = Path.Combine(folder, $"{language}.png");

        Directory.CreateDirectory(folder);

        // Written out rather than handed over as a data URL: a page that can be opened in a browser
        // is how anybody works out why theirs looks wrong, and relative paths inside it — a logo,
        // a typeface — resolve the way they would anywhere else.
        await File.WriteAllTextAsync(source, filled);

        await Photographer.ShootAsync(
            Photographer.UrlFor(source), picture, width, height, selector, transparent);

        return picture;
    }

    private static string Template(string asset)
    {
        var name = $"Cueline.Cli.Assets.{asset}";

        using var stream = typeof(Dressing).GetTypeInfo().Assembly.GetManifestResourceStream(name)
            ?? throw new RenderException($"'{name}' is missing from the Cueline command line.");

        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}

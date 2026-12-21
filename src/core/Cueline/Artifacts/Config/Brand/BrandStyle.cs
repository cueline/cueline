using System.Text;

namespace Cueline.Artifacts;

/// <summary>
/// The project's <c>"brand"</c>, resolved: every role filled — with the project's own value, or with
/// Cueline's where the project says nothing — and turned into the one style sheet every page Cueline
/// draws is given: the title card, the end slate, the agenda, the mark in the corner, the guide and
/// the index of films.
/// <para>
/// <b>Cueline's own brand is the default.</b> The roles default to the colours and the typeface of
/// Cueline's own cards, so a project without <c>"brand"</c> gets exactly those cards. The guide and
/// the mark in the corner are not drawn in those colours — the
/// guide is a page for reading, light or dark as the reader likes it — so they take only the roles a
/// project actually declares.
/// </para>
/// <para>
/// The style sheet (<see cref="Sheet"/>) holds the roles as CSS variables — <c>--cueline-background</c>,
/// <c>--cueline-surface</c>, <c>--cueline-text</c>, <c>--cueline-muted</c>, <c>--cueline-accent</c>,
/// <c>--cueline-font-heading</c>, <c>--cueline-font-body</c>, <c>--cueline-logo</c> — and the rules for
/// the pages that carry a body class: <c>cueline-card</c>, <c>cueline-agenda</c>, <c>cueline-guide</c>,
/// <c>cueline-watermark</c>, <c>cueline-index</c>. The project's own <c>brand.css</c> comes after it
/// (<see cref="Head"/>), so it can change anything.
/// </para>
/// </summary>
internal sealed record BrandStyle
{
    /// <summary>Behind the cards, by default.</summary>
    public const string DefaultBackground = "#14161b";

    /// <summary>The panels and the lines between rows: the agenda's rules, the end slate's story box.</summary>
    public const string DefaultSurface = "#2a2e37";

    /// <summary>The cards' type.</summary>
    public const string DefaultText = "#f4f5f7";

    /// <summary>The cards' quieter type: a chapter's length, the film's title under the end slate's line.</summary>
    public const string DefaultMuted = "#9aa1ad";

    /// <summary>The bar under a card's title and an agenda's numbers.</summary>
    public const string DefaultAccent = "#6f9bff";

    /// <summary>The typeface the cards are set in by default, with the fallbacks after it.</summary>
    public const string DefaultFonts = "\"Segoe UI\", system-ui, -apple-system, sans-serif";

    /// <summary>The body class of the guide written beside a film.</summary>
    public const string GuideClass = "cueline-guide";

    /// <summary>The body class of the mark in the corner of a film.</summary>
    public const string WatermarkClass = "cueline-watermark";

    /// <summary>The body class of the index of films.</summary>
    public const string IndexClass = "cueline-index";

    /// <summary>Cueline's own brand: what a project without <c>"brand"</c> gets.</summary>
    public static BrandStyle Default { get; } = new();

    /// <summary>The product's name, or <c>null</c>.</summary>
    public string? Name { get; init; }

    /// <summary>Behind everything, <c>#rrggbb</c>.</summary>
    public string Background { get; init; } = DefaultBackground;

    /// <summary>Behind panels, on top of the background, <c>#rrggbb</c>.</summary>
    public string Surface { get; init; } = DefaultSurface;

    /// <summary>Text, <c>#rrggbb</c>.</summary>
    public string Text { get; init; } = DefaultText;

    /// <summary>Text that says less, <c>#rrggbb</c>.</summary>
    public string Muted { get; init; } = DefaultMuted;

    /// <summary>What stands out, <c>#rrggbb</c>.</summary>
    public string Accent { get; init; } = DefaultAccent;

    /// <summary>The titles' <c>font-family</c>, fallbacks included.</summary>
    public string HeadingFont { get; init; } = DefaultFonts;

    /// <summary>Everything else's <c>font-family</c>, fallbacks included.</summary>
    public string BodyFont { get; init; } = DefaultFonts;

    /// <summary>The logo, as an absolute path, or <c>null</c> for Cueline's own mark.</summary>
    public string? Logo { get; init; }

    /// <summary>The project's own style sheet, as an absolute path, or <c>null</c> for none.</summary>
    public string? Css { get; init; }

    /// <summary>What the project wrote, so the pages that take only declared roles know which those are.</summary>
    public BrandEntry Declared { get; init; } = new();

    /// <summary>
    /// Whether the project says anything at all in <c>"brand"</c>. A project that does gets cards
    /// Cueline composes from it; one that does not keeps the default cards.
    /// </summary>
    public bool IsDeclared => Declares(Declared);

    /// <summary>Whether <paramref name="brand"/> says anything: a name, a logo, a style sheet, a colour or a font.</summary>
    public static bool Declares(BrandEntry? brand)
        => brand is not null
            && (brand.Name is not null || brand.Logo is not null || brand.Css is not null
                || brand.Colors.Background is not null || brand.Colors.Surface is not null || brand.Colors.Text is not null
                || brand.Colors.Muted is not null || brand.Colors.Accent is not null
                || brand.Fonts.Heading is not null || brand.Fonts.Body is not null);

    /// <summary>
    /// The project's brand with every role filled, its colours checked and its files found.
    /// </summary>
    /// <param name="brand">What the project wrote, or <c>null</c> for nothing.</param>
    /// <param name="paths">The project's folders, which the logo and the style sheet are found in.</param>
    /// <exception cref="ProjectConfigException">A colour that is not one, a font name that cannot be written in CSS, or a file that is not there.</exception>
    public static BrandStyle From(BrandEntry? brand, ProjectPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        brand ??= new BrandEntry();

        return new BrandStyle
        {
            Name = string.IsNullOrWhiteSpace(brand.Name) ? null : brand.Name.Trim(),
            Background = Color(brand.Colors.Background, "background") ?? DefaultBackground,
            Surface = Color(brand.Colors.Surface, "surface") ?? DefaultSurface,
            Text = Color(brand.Colors.Text, "text") ?? DefaultText,
            Muted = Color(brand.Colors.Muted, "muted") ?? DefaultMuted,
            Accent = Color(brand.Colors.Accent, "accent") ?? DefaultAccent,
            HeadingFont = Fonts(brand.Fonts.Heading, "heading") ?? DefaultFonts,
            BodyFont = Fonts(brand.Fonts.Body, "body") ?? DefaultFonts,
            Logo = File(brand.Logo, "brand.logo", paths),
            Css = File(brand.Css, "brand.css", paths),
            Declared = brand,
        };
    }

    /// <summary>
    /// A colour of <c>"brand.colors"</c> as <c>#rrggbb</c> in lower case, or <c>null</c> when the project
    /// left the role out.
    /// </summary>
    /// <param name="value">The colour as written.</param>
    /// <param name="role"><c>accent</c>, <c>background</c>…, for the message.</param>
    /// <exception cref="ProjectConfigException">It is not <c>#rrggbb</c> or <c>#rgb</c>.</exception>
    public static string? Color(string? value, string role)
    {
        if (value is null)
            return null;

        if (!value.Trim().StartsWith('#') || HexColor.Digits(value) is not { } digits)
        {
            throw new ProjectConfigException(
                $"cueline.json: \"brand.colors.{role}\" is \"{value}\"; write it as #rrggbb or #rgb.");
        }

        return "#" + digits;
    }

    /// <summary>
    /// The roles as CSS variables on <c>:root</c>: what a page of the project's own uses to look like
    /// the rest — <c>var(--cueline-accent)</c>.
    /// </summary>
    public string Variables()
    {
        var css = new StringBuilder();

        css.Append(":root {\n")
            .Append("  --cueline-background: ").Append(Background).Append(";\n")
            .Append("  --cueline-surface: ").Append(Surface).Append(";\n")
            .Append("  --cueline-text: ").Append(Text).Append(";\n")
            .Append("  --cueline-muted: ").Append(Muted).Append(";\n")
            .Append("  --cueline-accent: ").Append(Accent).Append(";\n")
            .Append("  --cueline-font-heading: ").Append(HeadingFont).Append(";\n")
            .Append("  --cueline-font-body: ").Append(BodyFont).Append(";\n")
            .Append("  --cueline-logo: ").Append(LogoUrl() is { } logo ? $"url(\"{logo}\")" : "none").Append(";\n")
            .Append("}\n");

        return css.ToString();
    }

    /// <summary>
    /// Cueline's <c>brand.css</c>: the variables, and the rules for every page Cueline draws, by its
    /// body class. The cards and the agenda are drawn from the variables in their own pages; the
    /// index takes every role; the guide and the mark in the corner take only the roles the project
    /// declared, so a project without <c>"brand"</c> sees their defaults.
    /// </summary>
    public string Sheet()
    {
        var css = new StringBuilder();

        css.Append("/* brand.css: Cueline's style for the pages it draws. The project's own brand.css comes after it. */\n")
            .Append(Variables())
            .Append("body.").Append(IndexClass).Append(" { background: var(--cueline-background); color: var(--cueline-text); font-family: var(--cueline-font-body); }\n")
            .Append("body.").Append(IndexClass).Append(" :is(h1, h2, h3) { font-family: var(--cueline-font-heading); }\n")
            .Append("body.").Append(IndexClass).Append(" a { color: var(--cueline-accent); }\n");

        var declared = Declared;
        var guide = new List<string>();

        if (declared.Colors.Background is not null)
            guide.Add("--page: var(--cueline-background);");
        if (declared.Colors.Surface is not null)
            guide.Add("--card: var(--cueline-surface);");
        if (declared.Colors.Text is not null)
            guide.Add("--text: var(--cueline-text);");
        if (declared.Colors.Muted is not null)
            guide.Add("--muted: var(--cueline-muted);");
        if (declared.Colors.Accent is not null)
            guide.Add("--accent: var(--cueline-accent);");
        if (declared.Fonts.Body is not null)
            guide.Add("font-family: var(--cueline-font-body);");

        if (guide.Count > 0)
            css.Append("body.").Append(GuideClass).Append(" { ").AppendJoin(' ', guide).Append(" }\n");

        if (declared.Fonts.Heading is not null)
            css.Append("body.").Append(GuideClass).Append(" :is(h1, h2) { font-family: var(--cueline-font-heading); }\n");

        var mark = new List<string>();
        var plate = declared.Colors.Surface is not null ? "--cueline-surface" : declared.Colors.Background is not null ? "--cueline-background" : null;

        // The plate stays see-through: a mark is laid over the application.
        if (plate is not null)
            mark.Add($"background: color-mix(in srgb, var({plate}) 58%, transparent);");
        if (declared.Colors.Text is not null)
            mark.Add("color: var(--cueline-text);");
        if (declared.Fonts.Body is not null)
            mark.Add("font-family: var(--cueline-font-body);");

        if (mark.Count > 0)
            css.Append("body.").Append(WatermarkClass).Append(" .mark { ").AppendJoin(' ', mark).Append(" }\n");

        return css.ToString();
    }

    /// <summary>
    /// What goes into a page's <c>&lt;head&gt;</c>: <see cref="Sheet"/> inside it, then a link to the
    /// project's own style sheet, last, so it can override anything.
    /// </summary>
    /// <param name="pageFolder">
    /// The folder the page is written to, so the link is relative to it — which is how the
    /// <c>url()</c>s inside the project's sheet keep resolving against the sheet — or <c>null</c> for an
    /// absolute <c>file:</c> address.
    /// </param>
    public string Head(string? pageFolder)
    {
        var head = new StringBuilder();

        head.Append("<style id=\"cueline-brand\">\n").Append(Sheet()).Append("</style>\n");

        if (Css is not null)
            head.Append("<link rel=\"stylesheet\" id=\"cueline-brand-project\" href=\"").Append(Attribute(Href(Css, pageFolder))).Append("\">\n");

        return head.ToString();
    }

    /// <summary>
    /// A page with <see cref="Head"/> put into it, just before <c>&lt;/head&gt;</c> — or before
    /// <c>&lt;body</c> when it has no head, or when it has neither, after its <c>&lt;html&gt;</c> or
    /// <c>&lt;!DOCTYPE&gt;</c>, and at the very start only when it has none of them: never before the
    /// doctype, which would put the page in quirks mode.
    /// </summary>
    /// <param name="html">The page.</param>
    /// <param name="pageFolder">The folder it is written to. See <see cref="Head"/>.</param>
    public string Apply(string html, string? pageFolder)
    {
        ArgumentNullException.ThrowIfNull(html);

        var head = Head(pageFolder);
        var at = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);

        if (at < 0)
            at = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);

        if (at < 0)
            at = AfterTag(html, "<html") ?? AfterTag(html, "<!doctype") ?? 0;

        return html.Insert(at, head);
    }

    /// <summary>Where the first tag starting with <paramref name="opening"/> ends, or <c>null</c> when there is none.</summary>
    private static int? AfterTag(string html, string opening)
    {
        var at = html.IndexOf(opening, StringComparison.OrdinalIgnoreCase);
        var end = at < 0 ? -1 : html.IndexOf('>', at);

        return end < 0 ? null : end + 1;
    }

    /// <summary>
    /// The logo as a <c>data:</c> address, so a page that carries it needs no file beside it; <c>null</c>
    /// for none. Read once: every card, agenda and page of a cut asks for it.
    /// </summary>
    public string? LogoUrl()
    {
        if (Logo is null)
            return null;

        return _logoUrl.For(Logo, Read);
    }

    private readonly LogoCache _logoUrl = new();

    private static string Read(string logo)
    {
        var type = Path.GetExtension(logo).ToLowerInvariant() switch
        {
            ".svg" => "image/svg+xml",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "image/png",
        };

        return $"data:{type};base64,{Convert.ToBase64String(System.IO.File.ReadAllBytes(logo))}";
    }

    /// <summary>
    /// The logo's address, kept for the file it was read from. Not part of what a brand is: two brands
    /// are equal whether either has been asked for its logo yet.
    /// </summary>
    private sealed class LogoCache
    {
        private (string Logo, string Url)? _kept;

        public string For(string logo, Func<string, string> read)
        {
            if (_kept is { } known && string.Equals(known.Logo, logo, StringComparison.Ordinal))
                return known.Url;

            var url = read(logo);

            _kept = (logo, url);

            return url;
        }

        public override bool Equals(object? obj) => obj is LogoCache;

        public override int GetHashCode() => 0;
    }

    private static string? Fonts(string? family, string role)
    {
        if (string.IsNullOrWhiteSpace(family))
            return null;

        var name = family.Trim();

        if (name.IndexOfAny(['"', '\\', ';', '{', '}', '<', '>']) >= 0)
        {
            throw new ProjectConfigException(
                $"cueline.json: \"brand.fonts.{role}\" is \"{family}\"; write one family's name, as the font calls itself — \"Inter\".");
        }

        return $"\"{name}\", {DefaultFonts}";
    }

    private static string? File(string? named, string key, ProjectPaths paths)
    {
        if (string.IsNullOrWhiteSpace(named))
            return null;

        var file = paths.Resolve(named);

        if (!System.IO.File.Exists(file))
        {
            throw new ProjectConfigException(
                $"cueline.json: \"{key}\" names '{named}', which is '{file}' — and it is not there. " +
                "A path is relative to the project; {assets} names the assets folder.");
        }

        return file;
    }

    private static string Href(string file, string? pageFolder)
    {
        if (pageFolder is not null)
        {
            var relative = Path.GetRelativePath(pageFolder, file);

            if (!Path.IsPathRooted(relative))
                return string.Join('/', relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Select(Uri.EscapeDataString));
        }

        return new Uri(file).AbsoluteUri;
    }

    private static string Attribute(string value) => value.Replace("&", "&amp;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal);
}

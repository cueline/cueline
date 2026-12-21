using System.Globalization;
using System.Text;

using Cueline.Artifacts;

namespace Cueline.Render;

internal sealed partial class Guide
{
    /// <summary>
    /// The same page as HTML — what someone opens in a browser, prints, or puts on an intranet
    /// without a Markdown renderer in between.
    /// <para>
    /// The same content as <see cref="Page(FilmPlan, StepsDocument, string)"/>, step for step: the
    /// narration as the instruction, the screen it happens on, and the control it is about, cropped
    /// from that screen and shown beside it. One file, its styling inside it, its pictures named
    /// relative to it — so the folder can be copied anywhere and still open. It follows the reader's
    /// light or dark setting.
    /// </para>
    /// <para>
    /// A search box at the top narrows the page to the steps whose words match, as the reader types —
    /// in the page itself, with nothing loaded from anywhere, so it works opened from a disk. Every
    /// step carries its <see cref="Anchor"/>, so a link from the application lands on it.
    /// </para>
    /// <para>
    /// Like the Markdown page, written from the plan alone, so it needs no ffmpeg and can be checked
    /// as text.
    /// </para>
    /// </summary>
    public static string Html(FilmPlan plan, StepsDocument steps, string language)
        => Html(plan, steps, language, null);

    /// <summary>
    /// The same page as HTML, in the project's brand: Cueline's <c>brand.css</c> in its head, the
    /// project's own after it, and <c>class="cueline-guide"</c> on its body. The guide takes only the
    /// roles the project declares — it is a page for reading, light or dark as the reader likes it —
    /// so a brand that declares nothing leaves it looking as it always has.
    /// </summary>
    /// <param name="plan">The film's plan.</param>
    /// <param name="steps">The story.</param>
    /// <param name="language">Which language.</param>
    /// <param name="brand">The project's brand, or <c>null</c> for the page exactly as it has always been.</param>
    public static string Html(FilmPlan plan, StepsDocument steps, string language, BrandStyle? brand)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(steps);

        return Html(From(plan), steps, language, brand, null, null);
    }

    /// <summary>
    /// The same page as HTML with the project's hand-written appendix (see <see cref="GuideAppendix"/>)
    /// after the steps.
    /// </summary>
    /// <param name="plan">The film's plan.</param>
    /// <param name="steps">The story.</param>
    /// <param name="language">Which language.</param>
    /// <param name="brand">The project's brand, or <c>null</c> for the page as it has always been.</param>
    /// <param name="appendix">The appendix as Markdown, or <c>null</c> for none.</param>
    public static string Html(FilmPlan plan, StepsDocument steps, string language, BrandStyle? brand, string? appendix)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(steps);

        return Html(From(plan), steps, language, brand, null, appendix);
    }

    private static string Html(IReadOnlyList<GuideStep> order, StepsDocument steps, string language, BrandStyle? brand, string? folder, string? appendix)
    {
        // A project that declares no brand gets the page exactly as it has always been, byte for byte.
        if (brand is { IsDeclared: false })
            brand = null;

        var title = steps.Titles.GetValueOrDefault(language, steps.Slug);
        var page = new StringBuilder();

        AppendTop(page, title, language, brand, folder);

        var open = false;

        foreach (var (frame, chapter, paragraphs, written) in Walk(order, steps, language))
        {
            if (chapter is not null)
            {
                if (open)
                    page.Append("</ol>\n");

                page.Append("<h2>").Append(Encode(chapter)).Append("</h2>\n");
                open = false;
            }

            if (paragraphs.Count == 0)
                continue;

            if (!open)
            {
                page.Append("<ol class=\"steps\" start=\"").Append(written.ToString(CultureInfo.InvariantCulture)).Append("\">\n");
                open = true;
            }

            AppendStep(page, written, Anchor(steps, frame.N), paragraphs, frame.Pictures);
        }

        if (open)
            page.Append("</ol>\n");

        if (appendix is not null)
            page.Append("<section class=\"appendix\">\n").Append(GuideAppendix.ToHtml(appendix)).Append("</section>\n");

        page.Append("</main>\n")
            .Append("</body>\n")
            .Append("</html>\n");

        return page.ToString();
    }

    /// <summary>The page down to its first step: the head, the title and the search box.</summary>
    private static void AppendTop(StringBuilder page, string title, string language, BrandStyle? brand, string? folder)
    {
        // The page's language as the steps.json it is written from names it, checked when that was read.
        var words = Words(Language.Parse(language));

        page.Append("<!DOCTYPE html>\n")
            .Append("<html lang=\"").Append(Encode(language)).Append("\">\n")
            .Append("<head>\n")
            .Append("<meta charset=\"utf-8\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<meta name=\"generator\" content=\"Cueline\">\n")
            .Append("<title>").Append(Encode(title)).Append("</title>\n")
            .Append("<style>\n").Append(HtmlStyle).Append("</style>\n")
            // After the page's own style, so the brand's roles and the project's sheet win over it.
            .Append(brand?.Head(folder) ?? string.Empty)
            .Append("</head>\n")
            .Append(brand is null ? "<body" : $"<body class=\"{BrandStyle.GuideClass}\"")
            .Append(" onhashchange=\"").Append(Encode(RevealScript)).Append("\">\n")
            .Append("<main>\n")
            .Append("<h1>").Append(Encode(title)).Append("</h1>\n")
            .Append("<div class=\"search\" role=\"search\">")
            .Append("<input type=\"search\" id=\"guide-search\" autocomplete=\"off\" placeholder=\"")
            .Append(Encode(words.Search)).Append("\" aria-label=\"").Append(Encode(words.Search))
            .Append("\" oninput=\"").Append(Encode(SearchScript)).Append("\">")
            .Append("<span id=\"guide-count\" aria-live=\"polite\"></span></div>\n")
            .Append("<p id=\"guide-none\" hidden>").Append(Encode(words.None)).Append("</p>\n");
    }

    /// <summary>One step: its number, its words and, when it has them, its pictures.</summary>
    private static void AppendStep(StringBuilder page, int written, string anchor, IReadOnlyList<string> paragraphs, StepPictures? pictures)
    {
        var number = written.ToString(CultureInfo.InvariantCulture);

        page.Append("<li class=\"step\" id=\"step-").Append(number).Append("\">\n")
            // The link that stays: the place on the page is counted per language, the anchor is not.
            .Append("<a class=\"anchor\" id=\"").Append(Encode(anchor)).Append("\" aria-hidden=\"true\"></a>\n")
            // The number written out rather than left to the list: a list item laid out as a grid
            // stops counting, and every step came out as 0.
            .Append("<span class=\"n\" aria-hidden=\"true\">").Append(number).Append("</span>\n")
            .Append("<div class=\"words\">\n");

        foreach (var paragraph in paragraphs)
            page.Append("<p>").Append(Encode(paragraph)).Append("</p>\n");

        page.Append("</div>\n");

        if (pictures is not null)
        {
            var alt = Encode(Shorten(paragraphs[0]));

            page.Append("<div class=\"pictures\">\n")
                .Append("<figure class=\"screen\"><img src=\"").Append(pictures.Screen)
                .Append("\" alt=\"").Append(alt).Append("\" loading=\"lazy\"></figure>\n");

            if (pictures.Control is { } control)
            {
                page.Append("<figure class=\"control\"><img src=\"").Append(control)
                    .Append("\" alt=\"").Append(alt).Append("\" loading=\"lazy\"></figure>\n");
            }

            page.Append("</div>\n");
        }

        page.Append("</li>\n");
    }

    /// <summary>
    /// Narrows the page to the steps whose words hold every word typed, ignoring case and accents —
    /// "lodz" finds "Łódź". A chapter with nothing left under it is hidden with its steps.
    /// <para>
    /// Written as the search box's own handler rather than as a script block: the page stays one
    /// file with nothing to load, and opens from a disk, a share or an intranet the same way.
    /// </para>
    /// </summary>
    private const string SearchScript =
        "var f=function(t){return t.normalize('NFD').replace(/[\\u0300-\\u036f]/g,'').replace(/[\u0142\u0141]/g,'l').toLowerCase()};" +
        "var w=f(this.value).split(/\\s+/).filter(Boolean),n=0,all=document.querySelectorAll('li.step');" +
        "all.forEach(function(li){var s=f((li.querySelector('.words')||li).textContent);var ok=w.every(function(x){return s.indexOf(x)>=0});li.hidden=!ok;if(ok)n++});" +
        "document.querySelectorAll('main > h2, main > ol.steps').forEach(function(e){var o=e.tagName=='OL'?e:e.nextElementSibling;" +
        "e.hidden=w.length>0&&!(o&&o.tagName=='OL'&&o.querySelector('li.step:not([hidden])'))});" +
        "document.getElementById('guide-count').textContent=w.length?n+' / '+all.length:'';" +
        "document.getElementById('guide-none').hidden=!w.length||n>0";

    /// <summary>A link to a step the search has hidden clears the search, so the link still lands.</summary>
    private const string RevealScript =
        "var h=location.hash.slice(1);try{h=decodeURIComponent(h)}catch(e){}var t=document.getElementById(h);" +
        "if(t&&t.closest('[hidden]')){var s=document.getElementById('guide-search');s.value='';" +
        "s.dispatchEvent(new Event('input'));t.scrollIntoView()}";

    /// <summary>The page's own few words, in its language — English where Cueline has none.</summary>
    private static (string Search, string None) Words(Language language)
        => language.Primary switch
        {
            "pl" => ("Szukaj w krokach", "Żaden krok nie pasuje."),
            _ => ("Search the steps", "No step matches."),
        };

    /// <summary>
    /// The page's styling, inside it so the page is one file. Plain on purpose: a guide is read, and
    /// the pictures are what carries it.
    /// </summary>
    private const string HtmlStyle =
        """
        :root { color-scheme: light dark; --text: #1f2328; --muted: #59636e; --line: #d1d9e0; --page: #ffffff; --card: #f6f8fa; --accent: #0969da; }
        @media (prefers-color-scheme: dark) { :root { --text: #e6edf3; --muted: #9198a1; --line: #3d444d; --page: #0d1117; --card: #151b23; --accent: #4493f8; } }
        * { box-sizing: border-box; }
        [hidden] { display: none !important; }
        body { margin: 0; background: var(--page); color: var(--text); font: 16px/1.6 system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; }
        main { max-width: 960px; margin: 0 auto; padding: 48px 24px 96px; }
        h1 { font-size: 2rem; line-height: 1.25; margin: 0 0 24px; }
        h2 { font-size: 1.35rem; margin: 48px 0 16px; padding-bottom: 8px; border-bottom: 1px solid var(--line); }
        .search { position: sticky; top: 0; z-index: 1; display: flex; gap: 12px; align-items: center; margin: 0 0 24px; padding: 12px 0; background: var(--page); }
        .search input { flex: 1; font: inherit; padding: 8px 12px; border: 1px solid var(--line); border-radius: 8px; background: var(--card); color: var(--text); }
        #guide-count, #guide-none { color: var(--muted); }
        ol.steps { list-style: none; padding: 0; margin: 0; }
        li.step { display: grid; grid-template-columns: 2.25rem 1fr; column-gap: 12px; margin: 0 0 40px; scroll-margin-top: 72px; }
        li.step:has(> a.anchor:target) .n { box-shadow: 0 0 0 4px color-mix(in srgb, var(--accent) 35%, transparent); }
        a.anchor { position: absolute; scroll-margin-top: 72px; }
        li.step .n { grid-row: 1 / span 2; width: 2rem; height: 2rem; border-radius: 50%; background: var(--accent); color: #fff; font-weight: 600; display: flex; align-items: center; justify-content: center; }
        .words p { margin: 0.2rem 0 0.75rem; }
        .pictures { grid-column: 2; display: flex; gap: 16px; align-items: flex-start; flex-wrap: wrap; }
        figure { margin: 0; border: 1px solid var(--line); border-radius: 8px; overflow: hidden; background: var(--card); }
        figure.screen { flex: 1 1 520px; }
        figure.control { flex: 0 1 240px; align-self: center; }
        figure img { display: block; width: 100%; height: auto; }
        .appendix { margin-top: 56px; padding-top: 8px; border-top: 1px solid var(--line); }
        .appendix img { max-width: 100%; height: auto; }
        .appendix pre { overflow-x: auto; padding: 12px; border-radius: 8px; background: var(--card); }
        @media print { main { padding: 0; } .search { display: none; } li.step { break-inside: avoid; } }

        """;

    /// <summary>The first sentence or so of a paragraph, for a picture's alternative text.</summary>
    private static string Shorten(string text)
        => text.Length <= 140 ? text : text[..137].TrimEnd() + "…";

    private static string Encode(string text) => System.Net.WebUtility.HtmlEncode(text);
}

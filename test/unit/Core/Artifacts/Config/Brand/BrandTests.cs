using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary>
/// <c>"brand"</c> as the one source of style: the cards, the agenda, the mark in the corner, the guide
/// and the marks drawn on the recording — and a project without it, which must look as it always has.
/// </summary>
public sealed class BrandTests : IDisposable
{
    private readonly TempFolder root = new();

    public BrandTests() => Directory.CreateDirectory(root);

    public void Dispose() => root.Dispose();

    // --- a project without "brand" -----------------------------------------------------------------

    /// <summary>
    /// Why: a project that says nothing in "brand" must get cards in exactly the colours and the
    /// typeface they have always had. Cueline's own brand is those values, to the value, and the
    /// variables every page is given say so; the pages Cueline ships fall back to the same values when
    /// opened on their own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Cuelines_own_brand_is_the_cards_colours_as_they_have_always_been()
    {
        var brand = BrandStyle.From(new BrandEntry(), ProjectPaths.Defaults(root));

        Assert.Equal(BrandStyle.Default, brand with { Declared = BrandStyle.Default.Declared });
        Assert.False(brand.IsDeclared);
        Assert.Equal(
            ":root {\n" +
            "  --cueline-background: #14161b;\n" +
            "  --cueline-surface: #2a2e37;\n" +
            "  --cueline-text: #f4f5f7;\n" +
            "  --cueline-muted: #9aa1ad;\n" +
            "  --cueline-accent: #6f9bff;\n" +
            "  --cueline-font-heading: \"Segoe UI\", system-ui, -apple-system, sans-serif;\n" +
            "  --cueline-font-body: \"Segoe UI\", system-ui, -apple-system, sans-serif;\n" +
            "  --cueline-logo: none;\n" +
            "}\n",
            brand.Variables());

        foreach (var page in new[] { "bumper.html", "outro.html", "agenda.html", "card.html" })
        {
            var html = Asset(page);

            Assert.Contains("var(--cueline-background, #14161b)", html, StringComparison.Ordinal);
            Assert.Contains("var(--cueline-text, #f4f5f7)", html, StringComparison.Ordinal);
            Assert.Contains("var(--cueline-accent, #6f9bff)", html, StringComparison.Ordinal);
            Assert.Contains("var(--cueline-font-body, \"Segoe UI\", system-ui, -apple-system, sans-serif)", html, StringComparison.Ordinal);
            Assert.DoesNotContain("background: #14161b", html, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Why: without "brand" and without "show", the title card and the end slate are the ones Cueline
    /// has always drawn — not a card composed from the brand — and the guide, the mark in the corner,
    /// the click ring, the cover over data and the inset's frame keep every colour they had.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Without_brand_every_card_and_mark_stays_as_it_was()
    {
        var look = new LookEntry { Bumper = new BumperEntry(), Outro = new OutroEntry() };
        var none = new BrandEntry();

        Assert.Null(Cut.CardShow(look, opening: true, BrandStyle.Default));
        Assert.Null(Cut.CardShow(look, opening: false, BrandStyle.Default));

        Assert.Null(ClickMark.From(null, none));
        Assert.Null(ClickMark.Branded(none));
        Assert.Equal(ClickMark.Default, ClickMark.From(new ClickEntry(), none));
        Assert.Null(RedactLook.From(null, none));
        Assert.Equal(RedactLook.DefaultColor, RedactLook.From(new RedactEntry(), none)!.Color);

        var inset = InsetLook.From(new InsetLookEntry(), none);
        Assert.Equal(("#ffffff", "#d0d7de", "#f43f5e"), (inset.Border, inset.Outline, inset.HighlightColor));

        // The sheet carries the variables, but nothing for the guide or the mark that a project did not declare.
        var sheet = BrandStyle.Default.Sheet();
        Assert.DoesNotContain("body.cueline-guide", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("body.cueline-watermark", sheet, StringComparison.Ordinal);

        // The guide written without a brand is the page it has always been.
        Assert.DoesNotContain("cueline-brand", Guide.Html(Plan(), Story(), "en"), StringComparison.Ordinal);
        Assert.Contains("<body onhashchange=", Guide.Html(Plan(), Story(), "en"), StringComparison.Ordinal);
    }

    // --- a project with "brand" -------------------------------------------------------------------

    /// <summary>
    /// Why: the brand's roles are the one source of style. Its colours and fonts become the variables
    /// every page is given; the guide and the mark in the corner take the roles the project declared
    /// (and only those); a role left out is Cueline's own.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Brand_colours_and_fonts_flow_into_the_cards_the_agenda_the_guide_and_the_mark()
    {
        var brand = Acme();

        var variables = brand.Variables();
        Assert.Contains("--cueline-background: #020617;", variables, StringComparison.Ordinal);
        Assert.Contains("--cueline-accent: #bf8f58;", variables, StringComparison.Ordinal);
        Assert.Contains("--cueline-surface: #2a2e37;", variables, StringComparison.Ordinal);
        Assert.Contains("--cueline-font-heading: \"Libre Baskerville\", \"Segoe UI\"", variables, StringComparison.Ordinal);
        Assert.Contains("--cueline-logo: url(\"data:image/svg+xml;base64,", variables, StringComparison.Ordinal);

        var sheet = brand.Sheet();
        Assert.Contains("body.cueline-guide { --page: var(--cueline-background); --text: var(--cueline-text); --accent: var(--cueline-accent); font-family: var(--cueline-font-body); }", sheet, StringComparison.Ordinal);
        Assert.DoesNotContain("--card:", sheet, StringComparison.Ordinal);
        Assert.Contains("body.cueline-guide :is(h1, h2) { font-family: var(--cueline-font-heading); }", sheet, StringComparison.Ordinal);
        Assert.Contains("body.cueline-watermark .mark { background: color-mix(in srgb, var(--cueline-background) 58%, transparent); color: var(--cueline-text);", sheet, StringComparison.Ordinal);
        Assert.Contains("body.cueline-index", sheet, StringComparison.Ordinal);

        var guide = Guide.Html(Plan(), Story(), "en", brand);
        Assert.Contains("<body class=\"cueline-guide\"", guide, StringComparison.Ordinal);
        Assert.Contains("--cueline-accent: #bf8f58;", guide, StringComparison.Ordinal);
        Assert.True(
            guide.IndexOf("<style id=\"cueline-brand\">", StringComparison.Ordinal) > guide.IndexOf("--page: #ffffff", StringComparison.Ordinal),
            "The brand's sheet comes after the guide's own style, so it wins.");

        var agenda = brand.Apply(Agenda.Page(Dressing.AgendaTemplate, "Plan", [new AgendaItem("One", 60_000)], "A film", "en"), root);
        Assert.Contains("<body class=\"cueline-agenda\">", agenda, StringComparison.Ordinal);
        Assert.True(agenda.IndexOf("--cueline-accent: #bf8f58;", StringComparison.Ordinal) < agenda.IndexOf("</head>", StringComparison.Ordinal));

        Assert.Contains("<body class=\"cueline-watermark\">", Asset("watermark.html"), StringComparison.Ordinal);
        Assert.Contains("<body class=\"cueline-card\">", Asset("bumper.html"), StringComparison.Ordinal);
        Assert.Contains("<body class=\"cueline-card\">", Asset("outro.html"), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the project's own brand.css is what lets it restyle anything Cueline draws, so it is put in
    /// last — after Cueline's sheet — and linked relative to the page, so the url()s inside it keep
    /// resolving against the sheet. A page without a head still gets it, before its body.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_projects_own_css_comes_last()
    {
        var brand = Acme();
        var page = Path.Combine(root, ".cueline", "work", "a-story", "bumper");

        var html = brand.Apply("<!DOCTYPE html><html><head><title>x</title></head><body class=\"cueline-card\"></body></html>", page);

        var cueline = html.IndexOf("<style id=\"cueline-brand\">", StringComparison.Ordinal);
        var own = html.IndexOf("<link rel=\"stylesheet\" id=\"cueline-brand-project\" href=\"../../../../assets/brand/cueline.css\">", StringComparison.Ordinal);

        Assert.True(cueline > 0 && own > cueline, html);
        Assert.True(own < html.IndexOf("</head>", StringComparison.Ordinal), html);

        var headless = brand.Apply("<p>x</p><body></body>", page);
        Assert.True(headless.IndexOf("cueline-brand-project", StringComparison.Ordinal) < headless.IndexOf("<body", StringComparison.Ordinal));

        Assert.EndsWith(">\n", brand.Head(null), StringComparison.Ordinal);
        Assert.Contains("href=\"file:///", brand.Head(null), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a card Cueline composes shows the fields the project asks for, in its order — logo, number,
    /// title, line, text — and leaves out a field with nothing to say rather than drawing it empty.
    /// With "brand" declared and no "show", the title card is the logo and the title and the end slate
    /// the logo and its line. A field that is not one, or one asked twice, is refused with the key named.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_composed_card_shows_the_fields_asked_for_in_order()
    {
        var brand = Acme();
        var words = new Dressing.CardWords("Bed & board", "a-story", "pl", "07", "basics", "zorbic.pl");

        var html = Dressing.Fill(Dressing.Card(["number", "title", "line", "text", "logo"], words, brand), words, null);

        var order = new[] { "class=\"number\">07<", "class=\"title\">Bed &amp; board<", "class=\"line\">basics<", "class=\"text\">zorbic.pl<", "class=\"logo\" role=\"img\" aria-label=\"Acme\"" }
            .Select(s => html.IndexOf(s, StringComparison.Ordinal))
            .ToList();
        Assert.All(order, i => Assert.True(i > 0, html));
        Assert.Equal(order.Order().ToList(), order);
        Assert.Contains("<p class=\"text\">", html, StringComparison.Ordinal);

        // Nothing to say: no number, no line, no text. Without a title the text is what the card says.
        var bare = Dressing.Card(["number", "line", "text", "logo"], new Dressing.CardWords("T", "s", "en", Text: "Made with Cueline"), BrandStyle.Default);
        Assert.DoesNotContain("class=\"number\"", bare, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"line\"", bare, StringComparison.Ordinal);
        Assert.Contains("<h1 class=\"text\">Made with Cueline</h1>", bare, StringComparison.Ordinal);
        Assert.Contains("class=\"board\"", bare, StringComparison.Ordinal);

        // A title that reads like a placeholder stays a title.
        var tricky = new Dressing.CardWords("{slug}", "a-story", "en");
        Assert.Contains("{slug}", System.Net.WebUtility.HtmlDecode(Dressing.Fill(Dressing.Card(["title"], tricky, brand), tricky, null)), StringComparison.Ordinal);

        var declared = new LookEntry { Opening = new OpeningEntry { Card = new BumperEntry() }, Outro = new OutroEntry() };
        Assert.Equal(CardFields.OpeningDefault, Cut.CardShow(declared, opening: true, brand));
        Assert.Equal(CardFields.ClosingDefault, Cut.CardShow(declared, opening: false, brand));
        Assert.Equal(new[] { "title" }, Cut.CardShow(new LookEntry { Bumper = new BumperEntry { Show = ["title"] } }, opening: true, BrandStyle.Default));
        Assert.Null(Cut.CardShow(new LookEntry { Bumper = new BumperEntry { Page = "card.html", Show = ["title"] } }, opening: true, brand));

        var unknown = Assert.Throws<ProjectConfigException>(() =>
            Cut.CardShow(new LookEntry { Opening = new OpeningEntry { Card = new BumperEntry { Show = ["titel"] } } }, opening: true, brand));
        Assert.Contains("\"look.opening.card.show\"", unknown.Message, StringComparison.Ordinal);
        Assert.Contains("\"title\"", unknown.Message, StringComparison.Ordinal);

        var twice = Assert.Throws<ProjectConfigException>(() =>
            Cut.CardShow(new LookEntry { Outro = new OutroEntry { Show = ["logo", "logo"] } }, opening: false, brand));
        Assert.Contains("\"look.outro.show\"", twice.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a colour written in "look" always wins over the brand's, and the brand tints a mark only
    /// with a role the project declared: the click ring and the inset's box take the accent, the
    /// inset's frame the surface and its outline the muted colour, and the cover the darker of the
    /// background and the text — so a cover still reads as one on a light brand. A desktop run, which
    /// draws no ring unless asked, still draws none.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void An_explicit_look_colour_wins_over_the_brand()
    {
        var brand = new BrandEntry
        {
            Colors = new BrandColorsEntry { Background = "#FFFFFF", Surface = "#0f172a", Text = "#1e293b", Muted = "#94a3b8", Accent = "#bf8f58" },
        };

        Assert.Equal("#bf8f58", ClickMark.Branded(brand)!.Css);
        Assert.Equal(44, ClickMark.Branded(brand)!.Size);
        Assert.Equal("#bf8f58", ClickMark.From(new ClickEntry { Size = 60 }, brand)!.Css);
        Assert.Equal("#00ff00", ClickMark.From(new ClickEntry { Color = "#0f0" }, brand)!.Css);
        Assert.Null(ClickMark.From(null, brand));

        Assert.Equal("#1e293b", RedactLook.From(null, brand)!.Color);
        Assert.False(RedactLook.From(null, brand)!.CoversAnything);
        Assert.Equal("#1e293b", RedactLook.From(new RedactEntry { Selectors = ["#x"] }, brand)!.Color);
        Assert.Equal("#ff0000", RedactLook.From(new RedactEntry { Color = "#ff0000" }, brand)!.Color);

        var branded = InsetLook.From(new InsetLookEntry(), brand);
        Assert.Equal(("#0f172a", "#94a3b8", "#bf8f58"), (branded.Border, branded.Outline, branded.HighlightColor));

        var own = InsetLook.From(new InsetLookEntry { Border = "#ffffff", Outline = "#000000", HighlightColor = "#f43f5e" }, brand);
        Assert.Equal(("#ffffff", "#000000", "#f43f5e"), (own.Border, own.Outline, own.HighlightColor));

        // Read from the file, as a project writes it: a colour written is a colour given, even Cueline's own.
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
            {
              "brand": { "colors": { "accent": "#bf8f58", "surface": "#0f172a" } },
              "look": { "inset": { "border": "#ffffff" }, "redact": { "color": "#111111" } }
            }
            """);
        var config = ProjectConfig.Load(root);

        Assert.True(config.Look.Inset.BorderGiven);
        Assert.False(config.Look.Inset.HighlightColorGiven);
        Assert.Equal(("#ffffff", "#bf8f58"), (InsetLook.From(config.Look.Inset, config.Brand).Border, InsetLook.From(config.Look.Inset, config.Brand).HighlightColor));
        Assert.Equal("#111111", RedactLook.From(config.Look.Redact, config.Brand)!.Color);
    }

    /// <summary>
    /// Why: "brand" is the project's — one value for every film, never per line or per variant — while
    /// what a card shows is cut-time, so a variant or a line may change it without recording again. A
    /// brand that names a colour that is not one, a font that cannot be written in CSS, or a file that is
    /// not there stops the cut with the key named, before anything is drawn.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Brand_is_the_projects_and_a_cards_fields_are_cut_time()
    {
        Assert.False(ConfigKeys.Find("brand.colors.accent")!.PerLine);
        Assert.False(ConfigKeys.Find("brand")!.PerVariant);

        foreach (var key in new[] { "look.opening.card.show", "look.opening.card.text.pl", "look.bumper.show", "look.closing.card.show", "look.outro.show" })
        {
            Assert.True(ConfigKeys.Find(key)!.PerVariant, key);
            Assert.True(ConfigKeys.Find(key)!.PerLine, key);
        }

        var paths = ProjectPaths.Defaults(root);

        Assert.Contains("\"brand.colors.accent\"", Assert.Throws<ProjectConfigException>(() =>
            BrandStyle.From(new BrandEntry { Colors = new BrandColorsEntry { Accent = "gold" } }, paths)).Message, StringComparison.Ordinal);
        Assert.Contains("\"brand.fonts.body\"", Assert.Throws<ProjectConfigException>(() =>
            BrandStyle.From(new BrandEntry { Fonts = new BrandFontsEntry { Body = "Inter; color: red" } }, paths)).Message, StringComparison.Ordinal);
        Assert.Contains("\"brand.logo\"", Assert.Throws<ProjectConfigException>(() =>
            BrandStyle.From(new BrandEntry { Logo = "assets/none.png" }, paths)).Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the brand's fonts are what the cards are set in, so a machine without them draws the cards
    /// in a fallback face. Doctor says so when "requires.fonts" does not list them — a hint, never a
    /// font added on the project's behalf.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Doctor_hints_at_brand_fonts_missing_from_requires()
    {
        var brand = new BrandEntry { Fonts = new BrandFontsEntry { Heading = "Libre Baskerville", Body = "Inter" } };

        var hints = Doctor.BrandFonts(brand, ["inter"]);

        Assert.Equal("Libre Baskerville", Assert.Single(hints).Split('"')[1]);
        Assert.Empty(Doctor.BrandFonts(new BrandEntry(), []));
    }

    /// <summary>
    /// Why: what a viewer sees is the photograph, so the colours have to arrive in the browser. A card
    /// Cueline composes is drawn in the brand's background, text and accent, with the project's own
    /// brand.css winning over all of it; the card a project without a brand gets is drawn in the
    /// colours it has always had.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_photographed_card_is_drawn_in_the_brand()
    {
        var brand = Acme();
        File.WriteAllText(brand.Css!, ".title { color: rgb(1, 2, 3); }");

        try
        {
            var branded = await Dressing.BumperAsync(
                null, CardFields.OpeningDefault, new Dressing.CardWords("Booking", "a-story", "en"), brand, Path.Combine(root, "branded"), 640, 360);
            var classic = await Dressing.BumperAsync(
                null, null, new Dressing.CardWords("Booking", "a-story", "en"), BrandStyle.From(new BrandEntry(), ProjectPaths.Defaults(root)), Path.Combine(root, "classic"), 640, 360);

            Assert.True(File.Exists(branded) && File.Exists(classic));

            using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync();
            var tab = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 640, Height = 360 } });

            await tab.GotoAsync(Photographer.UrlFor(Path.ChangeExtension(branded, ".html")));
            Assert.Equal("rgb(2, 6, 23)", await Style(tab, "body", "backgroundColor"));
            Assert.Equal("rgb(1, 2, 3)", await Style(tab, ".title", "color"));
            Assert.Equal("rgb(191, 143, 88)", await Style(tab, ".rule", "backgroundColor"));
            Assert.StartsWith("\"Libre Baskerville\"", await Style(tab, ".title", "fontFamily"), StringComparison.Ordinal);
            Assert.Contains("data:image/svg+xml", await Style(tab, ".logo", "backgroundImage"), StringComparison.Ordinal);

            await tab.GotoAsync(Photographer.UrlFor(Path.ChangeExtension(classic, ".html")));
            Assert.Equal("rgb(20, 22, 27)", await Style(tab, "body", "backgroundColor"));
            Assert.Equal("rgb(244, 245, 247)", await Style(tab, "h1", "color"));
            Assert.Equal("rgb(111, 155, 255)", await Style(tab, ".rule", "backgroundColor"));
            Assert.StartsWith("\"Segoe UI\"", await Style(tab, "h1", "fontFamily"), StringComparison.Ordinal);
        }
        catch (PlaywrightException ex) when (ex.Message.Contains("Executable doesn't exist", StringComparison.Ordinal))
        {
            Assert.Skip("Chromium is not installed for Playwright on this machine.");
        }
    }

    // --- material --------------------------------------------------------------------------------

    private static Task<string> Style(IPage tab, string selector, string property)
        => tab.EvaluateAsync<string>($"() => getComputedStyle(document.querySelector('{selector}')).{property}");

    /// <summary>A brand as a project writes it: some roles declared, a logo and a style sheet of its own.</summary>
    private BrandStyle Acme()
    {
        var folder = Path.Combine(root, "assets", "brand");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "logo.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"/>");
        File.WriteAllText(Path.Combine(folder, "cueline.css"), "/* the project's own */");

        return BrandStyle.From(
            new BrandEntry
            {
                Name = "Acme",
                Logo = "assets/brand/logo.svg",
                Colors = new BrandColorsEntry { Background = "#020617", Text = "#f1ece4", Accent = "#BF8F58" },
                Fonts = new BrandFontsEntry { Heading = "Libre Baskerville", Body = "Inter" },
                Css = "assets/brand/cueline.css",
            },
            ProjectPaths.Defaults(root));
    }

    private static string Asset(string name)
    {
        using var stream = typeof(Dressing).Assembly.GetManifestResourceStream($"Cueline.Cli.Assets.{name}")!;
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }

    private static FilmPlan Plan() => new([new FilmSegment(1, 0, 4000)], [], [new StepFrame(1, 1000)], 4000);

    private static StepsDocument Story()
        => new("1", "a-story", 0, 0, false, ["en"], new Dictionary<string, string> { ["en"] = "A story" },
        [
            new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new("Start", ["Open the calendar."]) }),
        ]);
}

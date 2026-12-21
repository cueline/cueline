using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The guide without a film, its anchors, its search box and its exports for documentation sites.
/// </summary>
public sealed class GuideExportTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-guide-export-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: a "?" button in the application links straight to a step, so the anchor has to stay put —
    /// built from the story's slug and the step's own number, never from its place on one language's
    /// page, which moves when a step is silent in that language.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Anchors_a_step_by_its_slug_and_number_in_every_language()
    {
        var english = Guide.Html(Plan(), Steps(), "en");
        var polish = Guide.Html(Plan(), Steps(), "pl");

        // Step 3 is the second step on the English page and the third on the Polish one; its anchor is the same.
        Assert.Contains("<a class=\"anchor\" id=\"booking-step-3\"", english);
        Assert.Contains("<a class=\"anchor\" id=\"booking-step-3\"", polish);
        Assert.Equal("booking-step-3", Guide.Anchor(Steps(), 3));
    }

    /// <summary>
    /// Why: a step named with Step.Anchor keeps its link whatever is inserted before it — the anchor
    /// a "?" button can rely on across releases.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Uses_the_name_a_step_was_given_for_its_anchor()
    {
        var steps = Steps() with
        {
            Steps = [.. Steps().Steps.Select(s => s.N == 3 ? s with { Anchor = "pick-a-date" } : s)],
        };

        Assert.Equal("booking-pick-a-date", Guide.Anchor(steps, 3));
        Assert.Contains("<a id=\"booking-pick-a-date\"></a>", Guide.Export(Guide.MkDocs, Plan(), steps, "en"));
    }

    /// <summary>
    /// Why: guide.md is what the conformance suite holds every renderer to; anchors and exports must not
    /// change a byte of it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_the_markdown_page_without_anchors()
    {
        var page = Guide.Page(Plan(), Steps(), "en");

        Assert.Equal(
            "# Booking a stay\n\n## Getting started\n\n**1.** Open the calendar.\n\n![](frames/step-01.png)\n\n" +
            "**2.** Pick a date.\n\n![](frames/step-03.png)\n\n![](frames/step-03-control.png)\n",
            page);
    }

    /// <summary>
    /// Why: MkDocs reads YAML front matter and "!!! note" admonitions; every step has an anchor before it
    /// and its pictures named relative to the page, so the page and its frames folder copy into a site together.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Exports_for_mkdocs_with_front_matter_an_admonition_and_an_anchor_per_step()
    {
        var page = Guide.Export(Guide.MkDocs, Plan(), Steps(), "en");

        Assert.StartsWith("---\ntitle: \"Booking a stay\"\n---\n\n# Booking a stay\n\n!!! note\n    Written by Cueline from the story `booking`.", page);
        Assert.Contains("\n<a id=\"booking-step-1\"></a>\n\n**1.** Open the calendar.\n", page);
        Assert.Contains("\n<a id=\"booking-step-3\"></a>\n\n**2.** Pick a date.\n", page);
        Assert.Contains("![Pick a date.](frames/step-03.png)", page);
        Assert.Contains("![Pick a date.](frames/step-03-control.png)", page);
        Assert.Contains("\n## Getting started\n", page);
        Assert.DoesNotContain("booking-step-2", page);
    }

    /// <summary>
    /// Why: Docusaurus reads Markdown as MDX, where a brace or an angle bracket in a narration stops the
    /// site's build; it shows the front matter's title itself, and resolves only pictures named "./…".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Exports_for_docusaurus_with_text_mdx_can_read()
    {
        var steps = Steps() with
        {
            Steps = [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, ["Type {name} into <input>."]) })],
        };

        var page = Guide.Export(Guide.Docusaurus, Plan(), steps, "en");

        Assert.StartsWith("---\nid: \"booking\"\ntitle: \"Booking a stay\"\n---\n\n:::note\n", page);
        Assert.DoesNotContain("# Booking a stay", page);
        Assert.Contains("**1.** Type \\{name\\} into &lt;input>.", page);
        Assert.Contains("](./frames/step-01.png)", page);
    }

    /// <summary>
    /// Why: DocFX finds a page by its uid and writes notes as "> [!NOTE]" alerts.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Exports_for_docfx_with_a_uid_and_an_alert()
    {
        var page = Guide.Export(Guide.DocFx, Plan(), Steps(), "pl");

        Assert.StartsWith("---\nuid: \"booking\"\ntitle: \"Rezerwacja\"\n---\n\n# Rezerwacja\n\n> [!NOTE]\n> Strona napisana przez Cueline", page);
        Assert.Contains("<a id=\"booking-step-2\"></a>\n\n**2.** Tylko po polsku.", page);
    }

    /// <summary>
    /// Why: a misspelt site has to stop the run before the browser is opened, not after; a list and a
    /// repeated option both work.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_sites_asked_for_and_refuses_one_it_does_not_know()
    {
        Assert.Equal([Guide.MkDocs, Guide.DocFx], Guide.Flavours(["MkDocs,docfx", "mkdocs"]));
        Assert.Empty(Guide.Flavours([]));

        var refused = Assert.Throws<RenderException>(() => Guide.Flavours(["sphinx"]));

        Assert.Contains("mkdocs, docusaurus, docfx", refused.Message);
    }

    /// <summary>
    /// Why: guide.html gets a search box that works offline, with nothing loaded from anywhere — the
    /// page stays one file.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Puts_a_search_box_on_the_page_that_needs_nothing_from_outside()
    {
        var html = Guide.Html(Plan(), Steps(), "pl");

        Assert.Contains("<input type=\"search\" id=\"guide-search\"", html);
        Assert.Contains("placeholder=\"Szukaj w krokach\"", html);
        Assert.Contains("oninput=\"", html);
        Assert.Contains("<p id=\"guide-none\" hidden>", html);
        Assert.Contains("[hidden] { display: none !important; }", html);
        Assert.DoesNotContain("src=\"http", html);
        Assert.DoesNotContain("://", html);
    }

    /// <summary>
    /// Why: --frames-only writes the guide from stills taken during the run, with no film and no ffmpeg —
    /// under the same names a film's guide uses, leaving out what the film would cut, a clip with no
    /// picture of its own, and an export not asked for this time.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_the_guide_from_stills_without_a_film()
    {
        var run = Path.Combine(root, "run");
        var into = Path.Combine(root, "film");

        Directory.CreateDirectory(Path.Combine(run, "stills"));
        Directory.CreateDirectory(Path.Combine(into, Guide.FrameFolder));
        File.WriteAllText(Path.Combine(run, "stills", "step-01.png"), "one");
        File.WriteAllText(Path.Combine(run, "stills", "step-03.png"), "three");
        File.WriteAllText(Path.Combine(run, "stills", "step-03-control.png"), "control");
        File.WriteAllText(Path.Combine(into, Guide.FrameFolder, "step-09.png"), "stale");
        File.WriteAllText(Path.Combine(into, Guide.ExportFileName(Guide.DocFx)), "stale");

        var stills = new StillsDocument("1",
        [
            new StillEntry(1, "stills/step-01.png"),
            new StillEntry(2),
            new StillEntry(3, "stills/step-03.png", "stills/step-03-control.png"),
        ]);

        var page = Guide.WriteFromStills(stills, run, Steps() with { SkipUntilStep = 1 }, "pl", into, html: true, [Guide.MkDocs]);

        Assert.Equal(Path.Combine(into, Guide.FileName), page);
        Assert.Equal(
            "# Rezerwacja\n\n**1.** Tylko po polsku.\n\n**2.** Wybierz datę.\n\n![](frames/step-03.png)\n\n![](frames/step-03-control.png)\n",
            File.ReadAllText(page));
        Assert.Equal("control", File.ReadAllText(Path.Combine(into, Guide.FrameFolder, "step-03-control.png")));
        Assert.False(File.Exists(Path.Combine(into, Guide.FrameFolder, "step-01.png")));
        Assert.False(File.Exists(Path.Combine(into, Guide.FrameFolder, "step-09.png")));
        Assert.True(File.Exists(Path.Combine(into, Guide.HtmlFileName)));
        Assert.True(File.Exists(Path.Combine(into, Guide.ExportFileName(Guide.MkDocs))));
        Assert.False(File.Exists(Path.Combine(into, Guide.ExportFileName(Guide.DocFx))));
    }

    /// <summary>
    /// Why: a still named in stills.json that is not on disk is a run that went wrong; the guide must say
    /// so rather than point at a picture that is not there.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_a_still_that_is_not_there()
    {
        var stills = new StillsDocument("1", [new StillEntry(1, "stills/step-01.png")]);

        var refused = Assert.Throws<RenderException>(
            () => Guide.WriteFromStills(stills, Path.Combine(root, "run"), Steps(), "en", Path.Combine(root, "film")));

        Assert.Contains("--frames-only", refused.Message);
    }

    /// <summary>
    /// Why: films that share a folder name their guide after themselves — 15-booking-pl.guide.md,
    /// 15-booking-pl.frames/ — and the page points at those pictures, so two films of one folder never
    /// overwrite each other's guide, while a film's own folder keeps guide.md and frames/.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_a_guide_named_after_its_film()
    {
        var run = Path.Combine(root, "run");
        var into = Path.Combine(root, "films");
        var files = GuideFiles.After("15-booking-pl");

        Directory.CreateDirectory(Path.Combine(run, "stills"));
        File.WriteAllText(Path.Combine(run, "stills", "step-03.png"), "three");
        File.WriteAllText(Path.Combine(run, "stills", "step-03-control.png"), "control");

        var stills = new StillsDocument("1", [new StillEntry(3, "stills/step-03.png", "stills/step-03-control.png")]);

        var page = Guide.WriteFromStills(stills, run, Steps(), "pl", into, html: true, [Guide.MkDocs], files);

        Assert.Equal(Path.Combine(into, "15-booking-pl.guide.md"), page);
        Assert.Contains("![](15-booking-pl.frames/step-03.png)", File.ReadAllText(page));
        Assert.Contains("15-booking-pl.frames/step-03-control.png", File.ReadAllText(Path.Combine(into, "15-booking-pl.guide.html")));
        Assert.Equal("three", File.ReadAllText(Path.Combine(into, "15-booking-pl.frames", "step-03.png")));
        Assert.True(File.Exists(Path.Combine(into, "15-booking-pl.guide.mkdocs.md")));
        Assert.False(File.Exists(Path.Combine(into, Guide.FileName)));
        Assert.False(Directory.Exists(Path.Combine(into, Guide.FrameFolder)));
    }

    private static FilmPlan Plan() => BookingGuide.Plan();

    private static StepsDocument Steps() => BookingGuide.Steps();
}

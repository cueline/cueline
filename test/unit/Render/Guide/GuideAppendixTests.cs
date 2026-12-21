using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The guide appendix: hand-written Markdown kept in <c>{assets}/guides/</c> and added to the end of
/// the written guide on every render, which otherwise empties the guide's folder each time.
/// </summary>
public sealed class GuideAppendixTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-appendix-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: a project's scripts may carry an "extended material" section meant for guide.html, and every
    /// render rewrote the guide without it. The appendix file survives
    /// renders and lands at the end of guide.md, guide.html and every export.
    /// </summary>
    [Fact]
    public void Is_added_to_the_end_of_every_page_the_guide_writes()
    {
        var (stills, run, into, guides) = Run();

        File.WriteAllText(Path.Combine(guides, "booking.pl.md"), "## Materiał rozszerzony\n\nWięcej o **rezerwacjach**.\n");

        var page = Guide.WriteFromStills(stills, run, Steps(), "pl", into, html: true, [Guide.MkDocs], appendixFolder: guides);

        var markdown = File.ReadAllText(page);
        var html = File.ReadAllText(Path.Combine(into, Guide.HtmlFileName));
        var export = File.ReadAllText(Path.Combine(into, Guide.ExportFileName(Guide.MkDocs)));

        Assert.EndsWith("![](frames/step-01.png)\n\n## Materiał rozszerzony\n\nWięcej o **rezerwacjach**.\n", markdown);
        Assert.Contains("<section class=\"appendix\">\n<h3>Materiał rozszerzony</h3>\n<p>Więcej o <strong>rezerwacjach</strong>.</p>\n</section>\n</main>", html);
        Assert.EndsWith("## Materiał rozszerzony\n\nWięcej o **rezerwacjach**.\n", export);
    }

    /// <summary>
    /// Why: one file can serve every language, and a language with a file of its own uses that one.
    /// </summary>
    [Fact]
    public void Prefers_the_language_s_own_file_over_the_shared_one()
    {
        var guides = Directory.CreateDirectory(Path.Combine(root, "guides")).FullName;

        File.WriteAllText(Path.Combine(guides, "booking.md"), "Shared.");
        File.WriteAllText(Path.Combine(guides, "booking.pl.md"), "Polski.");

        Assert.Equal("Polski.", GuideAppendix.Read(guides, StorySlug.Parse("booking"), Language.Parse("pl")));
        Assert.Equal("Shared.", GuideAppendix.Read(guides, StorySlug.Parse("booking"), Language.Parse("en")));
        Assert.Null(GuideAppendix.Read(guides, StorySlug.Parse("other"), Language.Parse("en")));
        Assert.Null(GuideAppendix.Read(Path.Combine(root, "missing"), StorySlug.Parse("booking"), Language.Parse("en")));
        Assert.Null(GuideAppendix.Read(null, StorySlug.Parse("booking"), Language.Parse("en")));
    }

    /// <summary>
    /// Why: with no appendix file the guide stays exactly what it was, byte for byte.
    /// </summary>
    [Fact]
    public void Changes_nothing_when_there_is_no_file()
    {
        var (stills, run, into, guides) = Run();

        var page = Guide.WriteFromStills(stills, run, Steps(), "pl", into, html: true, appendixFolder: guides);

        Assert.Equal("# Rezerwacja\n\n**1.** Otwórz kalendarz.\n\n![](frames/step-01.png)\n", File.ReadAllText(page));
        Assert.DoesNotContain("appendix\">", File.ReadAllText(Path.Combine(into, Guide.HtmlFileName)));
    }

    /// <summary>
    /// Why: the appendix is written by people, so guide.html shows the common Markdown as markup and
    /// everything else as text — a stray tag or a script link never becomes part of the page.
    /// </summary>
    [Fact]
    public void Turns_common_markdown_into_html_and_leaves_the_rest_as_text()
    {
        var html = GuideAppendix.ToHtml(
            "# Title\n\nLine one\nline two with `<b>` and *stress*.\n\n- one\n- [two](https://example.com/a)\n\n1. first\n2. ![pic](img/a.png)\n\n" +
            "```\nvar x = 1 < 2;\n```\n\n<script>alert(1)</script> [bad](javascript:void)");

        Assert.Equal(
            "<h2>Title</h2>\n" +
            "<p>Line one line two with <code>&lt;b&gt;</code> and <em>stress</em>.</p>\n" +
            "<ul>\n<li>one</li>\n<li><a href=\"https://example.com/a\">two</a></li>\n</ul>\n" +
            "<ol>\n<li>first</li>\n<li><img src=\"img/a.png\" alt=\"pic\" loading=\"lazy\"></li>\n</ol>\n" +
            "<pre><code>var x = 1 &lt; 2;</code></pre>\n" +
            "<p>&lt;script&gt;alert(1)&lt;/script&gt; <a href=\"#\">bad</a></p>\n",
            html);
    }

    private (StillsDocument Stills, string Run, string Into, string Guides) Run()
    {
        var run = Path.Combine(root, "run");
        var into = Path.Combine(root, "film");
        var guides = Directory.CreateDirectory(Path.Combine(root, "assets", GuideAppendix.FolderName)).FullName;

        Directory.CreateDirectory(Path.Combine(run, "stills"));
        File.WriteAllText(Path.Combine(run, "stills", "step-01.png"), "one");

        return (new StillsDocument("1", [new StillEntry(1, "stills/step-01.png")]), run, into, guides);
    }

    private static StepsDocument Steps()
        => new("1", "booking", 0, 0, false, ["en", "pl"], new Dictionary<string, string> { ["en"] = "Booking a stay", ["pl"] = "Rezerwacja" },
        [
            new StepEntry(1, "action", new Dictionary<string, LineEntry>
            {
                ["en"] = new(null, ["Open the calendar."]),
                ["pl"] = new(null, ["Otwórz kalendarz."]),
            }),
        ]);
}

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// guide.html — the written guide as a page for a browser, beside guide.md.
/// </summary>
public sealed class GuideHtmlTests
{
    /// <summary>
    /// Why: a text instruction is made from pictures of the clicked elements, as a
    /// page. Each step carries its words, the screen it happens on and the cropped control — the same
    /// pictures guide.md names, relative to the page so the folder can be copied anywhere.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Shows_each_step_s_words_screen_and_control_with_relative_paths()
    {
        var html = Guide.Html(Plan(), Steps(), "en");

        Assert.StartsWith("<!DOCTYPE html>\n<html lang=\"en\">", html);
        Assert.Contains("<title>Booking a stay</title>", html);
        Assert.Contains("<h2>Getting started</h2>", html);
        Assert.Contains("<p>Open the calendar.</p>", html);
        Assert.Contains("<p>Pick a date.</p>", html);
        Assert.Contains("<img src=\"frames/step-01.png\"", html);
        Assert.Contains("<img src=\"frames/step-03.png\"", html);
        Assert.Contains("<img src=\"frames/step-03-control.png\"", html);
        Assert.DoesNotContain("step-01-control", html);
        Assert.DoesNotContain("file:", html);
        Assert.DoesNotContain("://", html);
    }

    /// <summary>
    /// Why: "step 2" has to mean the same in guide.md and guide.html — a step that says nothing in
    /// a language is left out of both, and the numbering continues across chapters.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Numbers_the_steps_the_way_the_markdown_page_does()
    {
        var html = Guide.Html(Plan(), Steps(), "en");
        var markdown = Guide.Page(Plan(), Steps(), "en");

        Assert.Contains("**2.** Pick a date.", markdown);
        Assert.Single(html.Split("<ol ").Skip(1));
        Assert.Contains("<li class=\"step\" id=\"step-2\">", html);
        Assert.DoesNotContain("frames/step-02.png", html);
    }

    /// <summary>
    /// Why: narration is prose and prose contains ampersands and angle brackets — a selector like
    /// &lt;input&gt; must show as text, not become markup.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Escapes_the_words_so_a_selector_shows_as_text()
    {
        var steps = Steps() with
        {
            Steps = [new StepEntry(1, "action", new Dictionary<string, LineEntry> { ["en"] = new(null, ["Find <input id=\"q\"> & type."]) })],
        };

        var html = Guide.Html(Plan(), steps, "en");

        Assert.Contains("<p>Find &lt;input id=&quot;q&quot;&gt; &amp; type.</p>", html);
    }

    /// <summary>
    /// Why: the page has to read well in a light and a dark browser and stand alone — its styling
    /// inside it, nothing fetched from anywhere.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Carries_its_own_light_and_dark_styling()
    {
        var html = Guide.Html(Plan(), Steps(), "pl");

        Assert.Contains("<html lang=\"pl\">", html);
        Assert.Contains("prefers-color-scheme: dark", html);
        Assert.Contains("color-scheme: light dark", html);
        Assert.DoesNotContain("<link", html);
        Assert.DoesNotContain("<script", html);
    }

    /// <summary>
    /// Why: the number beside each step is written into the page. Left to the list's own counter it
    /// came out as 0 on every step in a real browser, because a list item laid out as a grid stops
    /// counting.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_each_step_s_number_into_the_page()
    {
        var html = Guide.Html(Plan(), Steps(), "en");

        Assert.Contains("<span class=\"n\" aria-hidden=\"true\">1</span>", html);
        Assert.Contains("<span class=\"n\" aria-hidden=\"true\">2</span>", html);
        Assert.DoesNotContain("counter(list-item)", html);
    }

    private static FilmPlan Plan() => BookingGuide.Plan();

    private static StepsDocument Steps() => BookingGuide.Steps();
}

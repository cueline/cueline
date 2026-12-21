using System.Text.RegularExpressions;

namespace Cueline.Tests;

/// <summary>
/// The reference site in <c>test/site</c>: the pages Cueline's own stories, conformance cases and
/// browser tests play on. A frozen case is only as steady as the page it was recorded on, so the site
/// is checked for what would make it drift — a broken link, something fetched from the network, markup
/// a browser has to repair.
/// </summary>
public sealed partial class ReferenceSiteTests
{
    private static readonly string[] Languages = ["en", "pl"];

    /// <summary>
    /// Why: every story starts from a page and goes somewhere by a link; a link to a page or an anchor
    /// that is not there fails a run for a reason that has nothing to do with Cueline. Every href, src
    /// and form action inside the site has to reach a file of the site, and every #anchor an id on
    /// the page it names.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_link_inside_the_site_reaches_a_page_and_an_anchor_that_are_there()
    {
        var broken = new List<string>();

        foreach (var page in SitePage.All())
        {
            foreach (var reference in page.References)
            {
                var (file, anchor) = Split(reference);
                var target = file.Length == 0 ? page.Path : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page.Path)!, file));

                if (!File.Exists(target))
                {
                    broken.Add($"{Shown(page.Path)}: {reference} (no file)");
                    continue;
                }

                if (anchor.Length > 0 && target.EndsWith(".html", StringComparison.Ordinal) && !SitePage.Read(target).Ids.Contains(anchor))
                    broken.Add($"{Shown(page.Path)}: {reference} (no #{anchor})");
            }
        }

        foreach (var css in Directory.GetFiles(SitePage.Root, "*.css", SearchOption.AllDirectories))
        {
            foreach (Match url in CssUrl().Matches(File.ReadAllText(css)))
            {
                if (!File.Exists(Path.Combine(Path.GetDirectoryName(css)!, url.Groups["path"].Value)))
                    broken.Add($"{Shown(css)}: url({url.Groups["path"].Value})");
            }
        }

        Assert.True(broken.Count == 0, "Links that lead nowhere:\n" + string.Join('\n', broken));
    }

    /// <summary>
    /// Why: the site must look the same on a build machine with no network as on a laptop, today and in
    /// a year — a font, a script or a picture from somewhere else would change the frozen pictures, or
    /// fail the run offline. No file of the site names an address with a scheme, except the SVG
    /// namespace, which is a name and is never fetched.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Nothing_in_the_site_is_fetched_from_anywhere_else()
    {
        var found = Directory.GetFiles(SitePage.Root, "*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".html" or ".css" or ".js" or ".svg")
            .SelectMany(f => External().Matches(File.ReadAllText(f))
                .Select(m => m.Value)
                .Where(address => address != "http://www.w3.org/2000/svg")
                .Select(address => $"{Shown(f)}: {address}"))
            .ToList();

        Assert.True(found.Count == 0, "Addresses outside the site:\n" + string.Join('\n', found));
    }

    /// <summary>
    /// Why: markup a browser has to repair is laid out differently by different browsers, and a box
    /// measured in Chromium would not be the box Selenium's Chrome or the next version draws. Every page
    /// declares its doctype, language, character set and title; every element that opens closes, in
    /// order; ids are unique; every picture has a text alternative and every label names a field.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_page_is_well_formed_html()
    {
        var problems = new List<string>();

        foreach (var page in SitePage.All())
        {
            var shown = Shown(page.Path);

            if (!page.Text.StartsWith("<!DOCTYPE html>", StringComparison.Ordinal))
                problems.Add($"{shown}: no <!DOCTYPE html> on the first line");

            if (page.Tags.FirstOrDefault(t => t.Name == "html" && !t.Closing) is not { } html || !html.Attributes.ContainsKey("lang"))
                problems.Add($"{shown}: <html> has no lang");

            if (!page.Tags.Any(t => t.Name == "meta" && t.Attributes.GetValueOrDefault("charset") == "utf-8"))
                problems.Add($"{shown}: no <meta charset=\"utf-8\">");

            if (page.Tags.Count(t => t.Name == "title" && !t.Closing) != 1)
                problems.Add($"{shown}: not exactly one <title>");

            problems.AddRange(Nesting(page).Select(p => $"{shown}: {p}"));

            problems.AddRange(page.Ids.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => $"{shown}: id '{g.Key}' is used {g.Count()} times"));

            problems.AddRange(page.Tags.Where(t => t.Name == "img" && !t.Attributes.ContainsKey("alt")).Select(t => $"{shown}: <img src=\"{t.Attributes.GetValueOrDefault("src")}\"> has no alt"));

            var ids = page.Ids.ToHashSet(StringComparer.Ordinal);

            problems.AddRange(page.Tags.Where(t => t.Name == "label" && t.Attributes.TryGetValue("for", out var field) && !ids.Contains(field)).Select(t => $"{shown}: <label for=\"{t.Attributes["for"]}\"> names no field"));
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    /// <summary>
    /// Why: stories are filmed once per language, and the language switch on every page leads to the
    /// same page in the other language. Every page exists in both, with the language it declares, and
    /// carries every element the stories and tests reach for by id.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_page_is_there_in_every_language_with_what_the_stories_reach_for()
    {
        var names = Languages
            .Select(language => Directory.GetFiles(Path.Combine(SitePage.Root, language), "*.html").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList())
            .ToList();

        Assert.NotEmpty(names[0]);
        Assert.Equal(names[0], names[1]);

        foreach (var language in Languages)
        {
            foreach (var name in names[0])
            {
                var page = SitePage.Read(Path.Combine(SitePage.Root, language, name!));
                var ids = page.Ids.ToHashSet(StringComparer.Ordinal);

                Assert.Equal(language, page.Tags.First(t => t.Name == "html").Attributes["lang"]);
                Assert.All(new[] { "q", "account", "languages", "content" }, id => Assert.Contains(id, ids));
            }

            var entry = SitePage.Read(Path.Combine(SitePage.Root, language, "lumenport.html")).Ids.ToHashSet(StringComparer.Ordinal);

            Assert.All(new[] { "title", "figure", "picture", "contents", "facts", "climate-table" }, id => Assert.Contains(id, entry));

            var form = SitePage.Read(Path.Combine(SitePage.Root, language, "contribute.html")).Ids.ToHashSet(StringComparer.Ordinal);

            Assert.All(new[] { "place", "kind", "notify", "send", "sent", "secrets" }, id => Assert.Contains(id, form));
        }
    }

    /// <summary>The tags that open and close out of order, or never close.</summary>
    private static IEnumerable<string> Nesting(SitePage page)
    {
        var open = new Stack<string>();

        foreach (var tag in page.Tags.Where(t => !SitePage.Void.Contains(t.Name)))
        {
            if (!tag.Closing)
            {
                open.Push(tag.Name);
                continue;
            }

            if (open.Count == 0 || open.Peek() != tag.Name)
            {
                yield return $"</{tag.Name}> closes {(open.Count == 0 ? "nothing" : $"<{open.Peek()}>")}";
                yield break;
            }

            open.Pop();
        }

        if (open.Count > 0)
            yield return $"<{string.Join(">, <", open)}> never closed";
    }

    private static (string File, string Anchor) Split(string reference)
    {
        var withoutQuery = reference.Split('?')[0];
        var hash = reference.IndexOf('#', StringComparison.Ordinal);
        var file = hash < 0 ? withoutQuery : withoutQuery.Split('#')[0];

        return (file, hash < 0 ? string.Empty : reference[(hash + 1)..]);
    }

    private static string Shown(string path) => Path.GetRelativePath(SitePage.Root, path).Replace('\\', '/');

    [GeneratedRegex("url\\(\"?(?<path>[^\")]+)\"?\\)")]
    private static partial Regex CssUrl();

    [GeneratedRegex("(?:https?:)?//[A-Za-z0-9.-]+\\.[A-Za-z]{2,}[^\\s\"'<>)]*")]
    private static partial Regex External();
}

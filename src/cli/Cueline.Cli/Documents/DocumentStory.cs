using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

using Cueline.Artifacts;

namespace Cueline.Cli.Documents;

/// <summary>
/// Turns a Markdown document into a film of the project: a board page per section and language in
/// <c>{assets}/&lt;slug&gt;/</c>, and a story of <c>Step.Clip</c> steps in <c>Stories/</c> that says each
/// section's paragraphs over its board.
/// <para>
/// Languages: the document is read in the project's first language; <c>&lt;name&gt;.&lt;lang&gt;.md</c>
/// beside it, with the same sections, makes the film in that language too. Made again from the
/// document whenever it changes — the story says so at its top, and a story the person wrote is never
/// overwritten.
/// </para>
/// </summary>
internal static partial class DocumentStory
{
    /// <summary>The line every story made here starts with, and the mark that it may be made again.</summary>
    internal const string Marker = "// Made by Cueline from a document (film_from_document). Change the document and make it again; changes here are lost.";

    private static readonly JsonSerializerOptions Literal = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Makes the boards and the story.</summary>
    /// <param name="root">The project's folder.</param>
    /// <param name="config">Its <c>cueline.json</c>.</param>
    /// <param name="paths">Its folders.</param>
    /// <param name="document">The document, a full path.</param>
    /// <param name="slug">The film's slug, or <c>null</c> to take it from the document's title.</param>
    /// <param name="description">
    /// What the film is about, in a sentence, in the document's language (the project's first), or <c>null</c>
    /// for none: the first paragraph of the narration stands in.
    /// </param>
    /// <exception cref="CuelineException">The document, its languages or the project cannot make a film; the message says why.</exception>
    public static DocumentMade Make(
        string root, ProjectConfig config, ProjectPaths paths, string document, string? slug, string? description = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(paths);

        var (ns, framework) = TestProject(root);
        var first = config.Languages.FirstOrDefault() ?? "en";
        var films = new Dictionary<string, DocumentFilm>(StringComparer.Ordinal)
        {
            [first] = DocumentFilm.Parse(File.ReadAllText(document), Path.GetFileName(document)),
        };

        foreach (var language in config.Languages.Skip(1))
        {
            var beside = Path.Combine(Path.GetDirectoryName(document)!, $"{Path.GetFileNameWithoutExtension(document)}.{language}.md");

            if (File.Exists(beside))
                films[language] = DocumentFilm.Parse(File.ReadAllText(beside), Path.GetFileName(beside));
        }

        var main = films[first];

        foreach (var (language, film) in films.Where(f => f.Key != first))
        {
            if (film.Sections.Count != main.Sections.Count)
                throw new CuelineException(
                    $"The {language} document has {film.Sections.Count} sections and the {first} one {main.Sections.Count}. " +
                    "Each language needs the same sections, in the same order.");
        }

        var written = slug is null ? SlugOf(main.Title) : slug.Trim();

        // Stricter than what a story may publish as: a slug made here also names a class and a folder
        // of boards, so it is kept to small letters, digits and hyphens.
        if (!SlugPattern().IsMatch(written))
            throw new CuelineException($"'{written}' is not a slug: small letters, digits and hyphens, e.g. marketing-strategy.");

        var name = StorySlug.Parse(written);

        var className = ClassOf(name);
        var storyFile = Path.Combine(root, "Stories", className + ".cs");

        if (File.Exists(storyFile) && !File.ReadAllText(storyFile).StartsWith(Marker, StringComparison.Ordinal))
            throw new CuelineException($"'{storyFile}' is a story of the project's own, not one made from a document. Give another slug.");

        var boards = Path.Combine(paths.Assets, name);
        Directory.CreateDirectory(boards);

        foreach (var (language, film) in films)
        {
            for (var i = 0; i < film.Sections.Count; i++)
            {
                if ((film.Sections[i].Scene ?? main.Sections[i].Scene) is null)
                    Write(Path.Combine(boards, $"{i + 1:00}-{language}.html"), BoardPage.Html(film.Title, film.Sections[i], config.Brand, language));
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(storyFile)!);
        Write(storyFile, Story(ns, framework, className, name, films, first, OneLine(description)));

        return new DocumentMade(
            name,
            storyFile,
            boards,
            [.. films.Keys],
            [.. config.Languages.Where(l => !films.ContainsKey(l))],
            [.. main.Sections.Select((s, i) => new BoardPlan(i + 1, s.Heading ?? main.Title, s.Points, s.Narration, s.Scene))]);
    }

    private static string Story(
        string ns, TestFramework framework, string className, StorySlug slug, Dictionary<string, DocumentFilm> films, string first,
        string? description)
    {
        var (usings, _, attribute) = Templates.StoryParts(framework, "Cueline.Playwright", "PlaywrightStoryTest");
        var main = films[first];
        var text = new StringBuilder();

        text.Append(Marker).Append("\n\nusing Cueline;\n").Append(usings)
            .Append(CultureInfo.InvariantCulture, $"\nnamespace {ns}.Stories;\n\n")
            .Append(CultureInfo.InvariantCulture, $"/// <summary>The film of the document \"{Xml(main.Title)}\": a board per section, read by the narrator.</summary>\n")
            .Append(CultureInfo.InvariantCulture, $"[CuelineStory(Slug = {C(slug)}, Title = {C(main.Title)})]\n");

        foreach (var (language, film) in films.Where(f => f.Key != first))
            text.Append(CultureInfo.InvariantCulture, $"[CuelineTitle({C(language)}, {C(film.Title)})]\n");

        // In the document's language only: the other languages' films are described by their own narration.
        if (description is not null)
            text.Append(CultureInfo.InvariantCulture, $"[CuelineDescription({C(first)}, {C(description)})]\n");

        text.Append(attribute)
            .Append(CultureInfo.InvariantCulture, $"public sealed class {className} : PlaywrightStoryTest\n{{\n")
            .Append("    protected override IEnumerable<Step> Story() =>\n    [\n");

        for (var i = 0; i < main.Sections.Count; i++)
        {
            var section = main.Sections[i];
            var scene = section.Scene;
            var clip = scene is null
                ? $"Step.Clip({C($"{{assets}}/{slug}/{i + 1:00}-{{lang}}.html")}, length: TimeSpan.FromSeconds({BoardPage.Seconds(section.Points.Count).ToString("0.0", CultureInfo.InvariantCulture)}))"
                : $"Step.Clip({C(scene)})";

            text.Append("        ").Append(clip);

            foreach (var (language, film) in films)
            {
                if (film.Sections[i].Heading is { } heading)
                    text.Append(CultureInfo.InvariantCulture, $"\n            .Chapter({C(language)}, {C(heading)})");
            }

            foreach (var (language, film) in films)
            {
                if (film.Sections[i].Narration.Length > 0)
                    text.Append(CultureInfo.InvariantCulture, $"\n            .Cue({C(language)}, {C(film.Sections[i].Narration)})");
            }

            text.Append(",\n\n");
        }

        text.Length -= 1;
        text.Append("    ];\n}\n");

        return text.ToString();
    }

    /// <summary>The project's namespace and test framework, read from its project file.</summary>
    private static (string Namespace, TestFramework Framework) TestProject(string root)
    {
        var projects = Directory.GetFiles(root, "*.csproj");

        if (projects.Length != 1)
            throw new CuelineException(
                $"A film from a document is made in a .NET project made by create_project; '{root}' has {projects.Length} project files.");

        var text = File.ReadAllText(projects[0]);

        if (text.Contains("Cueline.Selenium", StringComparison.Ordinal) || text.Contains("Cueline.Desktop", StringComparison.Ordinal))
            throw new CuelineException("A film from a document needs a browser project on Playwright, as create_project makes; this one is Selenium or desktop.");

        var framework = text.Contains("Cueline.Playwright.NUnit", StringComparison.Ordinal) ? TestFramework.NUnit
            : text.Contains("Cueline.Playwright.MSTest", StringComparison.Ordinal) ? TestFramework.MSTest
            : TestFramework.XUnit;

        return (Path.GetFileNameWithoutExtension(projects[0]), framework);
    }

    /// <summary>A slug from a title: letters without their accents, small, joined by hyphens.</summary>
    internal static string SlugOf(string title)
    {
        var folded = new StringBuilder();

        foreach (var c in title.Replace('ł', 'l').Replace('Ł', 'L').Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                folded.Append(char.ToLowerInvariant(c));
        }

        var slug = NotSlug().Replace(folded.ToString(), "-").Trim('-');

        if (slug.Length > 60)
            slug = slug[..60].TrimEnd('-');

        return slug.Length > 0 ? slug : "document";
    }

    /// <summary>A class name from a slug: <c>marketing-strategy</c> → <c>MarketingStrategy</c>, never starting with a digit.</summary>
    internal static string ClassOf(string slug)
    {
        var name = string.Concat(slug.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

        return char.IsDigit(name[0]) ? "Film" + name : name;
    }

    private static string C(string text) => JsonSerializer.Serialize(text, Literal);

    /// <summary>A description as one line, or <c>null</c> for none: the story's attribute holds one paragraph.</summary>
    private static string? OneLine(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : Spaces().Replace(text, " ").Trim();

    private static string Xml(string text) => text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

    private static void Write(string path, string text)
        => File.WriteAllText(path, text.ReplaceLineEndings("\n"), new UTF8Encoding(false));

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}

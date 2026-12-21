using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;

using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

/// <summary>
/// <c>cueline index</c>: the page that lists every film of the project, as <c>"index"</c> in
/// <c>cueline.json</c> describes it — one HTML file with everything it shows written into it, so it
/// opens from the disk, from a copied or zipped folder, with no server and nothing else beside it.
/// <para>
/// A tab per line (one when there are no lines), and in each <b>Films</b> and <b>Materials</b>: the
/// films to play, and what was made with each — the guide's pictures with their chapters and what is
/// said over them, subtitles, the poster, variants and versions for feeds — and the project's own
/// files, only where <c>"index.extra"</c> names them. A search goes through all of it, down to the
/// sentence, and opens the film where that step starts.
/// </para>
/// <para>
/// Made from the <see cref="FilmManifest"/> the cut writes beside every film, never from the stories'
/// code: the page can be made again at any time without the test assembly. Every cut and every
/// frames-only render makes it again when <c>cueline.json</c> has <c>"index"</c>; <c>cueline index</c>
/// makes it on demand, with or without the key.
/// </para>
/// </summary>
internal static partial class FilmIndex
{
    /// <summary>The class of the page's <c>&lt;body&gt;</c>, for a project's own style sheet to aim at.</summary>
    public const string BodyClass = "cueline-index";

    /// <summary>What the page is called when <c>"index.path"</c> does not say: in the films folder.</summary>
    public const string DefaultFileName = "index.html";

    /// <summary>The shape of the data written into the page.</summary>
    public const string DataFormat = "index/1";

    /// <summary>The id of the <c>&lt;script&gt;</c> the data is written into.</summary>
    public const string DataElementId = "cueline-index-data";

    private static readonly JsonSerializerOptions Embedding = new()
    {
        // Letters stay letters; what HTML could read as markup (<, >, &, quotes) is escaped, so no
        // title or sentence can ever close the script it is written into.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    /// <summary>Runs the command with the arguments after <c>index</c>.</summary>
    public static Task<int> RunAsync(string[] args)
        => Task.FromResult(Run(args, Directory.GetCurrentDirectory(), Console.Out));

    /// <summary>Writes the page of the project above <paramref name="from"/>, saying where to <paramref name="output"/>.</summary>
    internal static int Run(string[] args, string from, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);

        foreach (var unknown in args)
            throw new CuelineException($"'cueline index' does not take '{unknown}'. Run it inside the project, with nothing after it.");

        var root = ProjectRoot.Find(from)
            ?? throw new CuelineException(
                $"There is no {ProjectConfig.FileName} in '{Path.GetFullPath(from)}' or above it. Run 'cueline index' inside the project.");

        Report(Write(root), output);

        return 0;
    }

    /// <summary>
    /// Makes the page again after films were made, when the project asks for one — <c>"index"</c> in
    /// <c>cueline.json</c> — and does nothing otherwise, so a project that never asked gets no new file.
    /// A page that cannot be written — for whatever reason — is a warning, not a failure: the films are
    /// made by then, and a film that is there must not be reported as a failed run.
    /// </summary>
    /// <param name="root">The project.</param>
    /// <param name="output">Where to say where the page went.</param>
    internal static void AfterFilms(string root, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(output);

        if (!Asked(root))
            return;

        try
        {
            Report(Write(root), output);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.Error.WriteLine(
                $"WARNING: index: {ex.Message} The films are made; run 'cueline index' once this is put right.");
        }
    }

    /// <summary>
    /// <c>--renew-index</c> on <c>render</c> and <c>cut</c>: once the film is made, the page is written
    /// even when <c>cueline.json</c> has no <c>"index"</c> — with it, the cut has written it already.
    /// </summary>
    /// <param name="code">What the command finished with: nothing is written after a failure.</param>
    /// <param name="rest">The command's arguments.</param>
    /// <param name="from">Where the project is found from.</param>
    internal static int Renew(int code, string[] rest, string from)
    {
        ArgumentNullException.ThrowIfNull(rest);

        if (code != 0 || !rest.Contains("--renew-index") || ProjectRoot.Find(from) is not { } root || Asked(root))
            return code;

        Report(Write(root), Console.Out);

        return code;
    }

    /// <summary>Whether <c>cueline.json</c> asks for the page: <c>"index"</c> in it, or in one of its lines.</summary>
    internal static bool Asked(string root)
    {
        if (ConfigLayers.Read(Path.Combine(root, ProjectConfig.FileName)) is not { } file)
            return false;

        return Child(file, "index") is not null
            || ConfigLayers.Section(file, "lines").Values.Any(line => Child(line, "index") is not null);
    }

    /// <summary>Builds the page and writes it where <c>"index.path"</c> says.</summary>
    internal static IndexPage Write(string root)
    {
        var page = Build(root);
        var folder = Path.GetDirectoryName(page.Path)!;

        Directory.CreateDirectory(folder);
        File.WriteAllText(page.Path, Html(page, BrandHead(page.Config, root, folder)), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        return page;
    }

    private static void Report(IndexPage page, TextWriter output)
    {
        foreach (var warning in page.Warnings)
            Console.Error.WriteLine($"WARNING: index: {warning}");

        output.WriteLine($"index      {page.Films} film(s) → {page.Path}");
    }

    /// <summary>
    /// Everything the page shows, read from <c>cueline.json</c> and the manifests beside the films —
    /// nothing written yet.
    /// </summary>
    internal static IndexPage Build(string root)
    {
        root = Path.GetFullPath(root);

        var config = ProjectConfig.Load(root);
        var paths = ProjectPaths.For(root, config);
        var path = string.IsNullOrWhiteSpace(config.Index.Path)
            ? Path.Combine(paths.Films, DefaultFileName)
            : paths.Resolve(config.Index.Path);
        var folder = Path.GetDirectoryName(path)!;
        var lines = config.Lines.Keys.ToDictionary(l => l, l => ProjectConfig.LoadFor(root, new ConfigScope(l)), StringComparer.Ordinal);
        var warnings = new List<string>();

        var manifests = Manifests(root, config, paths);

        var byTab = manifests
            .GroupBy(m => config.Lines.Count == 0 ? string.Empty : m.Manifest.Line ?? string.Empty, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var tabs = new JsonArray();
        var films = 0;

        foreach (var name in TabOrder(config, byTab.Keys))
        {
            var settings = lines.GetValueOrDefault(name) ?? config;
            var own = LineIndex(config, name);
            var listed = Films(byTab.GetValueOrDefault(name) ?? [], settings.Index.Show, folder);

            films += listed.Count;

            tabs.Add(new JsonObject
            {
                ["name"] = name.Length == 0 ? null : name,
                ["title"] = Texts(Child(own, "title")),
                ["intro"] = Texts(Child(own, "intro")),
                ["show"] = Show(settings.Index.Show),
                ["films"] = listed,
                ["extra"] = Extra(settings.Index.Extra, paths, folder, path, warnings, settings.Index.Show.Folders),
            });
        }

        var languages = config.Languages
            .Concat(manifests.Select(m => m.Manifest.Language))
            .Concat(config.Index.Title.Keys)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var data = new JsonObject
        {
            ["cueline"] = DataFormat,
            ["languages"] = new JsonArray([.. languages.Select(l => (JsonNode)JsonValue.Create(l))]),
            ["title"] = Texts(config.Index.Title),
            ["intro"] = Texts(config.Index.Intro),
            ["name"] = config.Brand.Name,
            ["search"] = config.Index.Search,
            ["tabs"] = tabs,
        };

        var title = languages.Select(l => config.Index.Title.GetValueOrDefault(l)).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t))
            ?? config.Brand.Name
            ?? "Films";

        return new IndexPage(path, data, title, languages.FirstOrDefault() ?? "en", films, warnings, config);
    }

    /// <summary>
    /// A tab per line, in the order cueline.json lists them; films of a line it no longer lists, or
    /// of none while there are lines, after them. Without lines, one tab of everything.
    /// </summary>
    private static List<string> TabOrder(ProjectConfig config, IEnumerable<string> found)
    {
        if (config.Lines.Count == 0)
            return [string.Empty];

        var tabs = found.ToList();

        return config.Lines.Keys
            .Concat(tabs.Where(k => k.Length > 0 && !config.Lines.ContainsKey(k)).Order(StringComparer.Ordinal))
            .Concat(tabs.Contains(string.Empty) ? [string.Empty] : [])
            .ToList();
    }

    /// <summary>A line's own <c>"index"</c> object, or an empty one.</summary>
    private static JsonObject LineIndex(ProjectConfig config, string name)
        => config.Lines.GetValueOrDefault(name) is { } line && Child(line, "index") is JsonObject own ? own : [];
}

using System.Text.Json;
using System.Text.RegularExpressions;

using Cueline.Cli.Installers;

namespace Cueline.Cli;

/// <summary>
/// An npm project whose end-to-end tests run on Playwright Test — the one <c>npm init playwright</c>
/// makes, or <c>npm init -y</c> with <c>@playwright/test</c> installed — read for what
/// <c>cueline init</c> and <c>cueline doctor</c> need to know about it. Nothing in it is changed:
/// <c>package.json</c> is the project's own, and npm is what changes it.
/// </summary>
/// <param name="Folder">The folder <c>package.json</c> is in.</param>
/// <param name="Dependencies">Every package <c>package.json</c> names, in any of its dependency lists.</param>
internal sealed partial record NodeProject(string Folder, IReadOnlySet<string> Dependencies)
{
    /// <summary>The npm package the stories are written with.</summary>
    public const string E2ePackage = "@cueline/e2e";

    /// <summary>Playwright Test's package.</summary>
    public const string PlaywrightTest = "@playwright/test";

    /// <summary>The command that plays the stories, as <c>"test.command"</c> in <c>cueline.json</c> says it.</summary>
    public const string TestCommand = "npx playwright test";

    /// <summary>The command that downloads the browser the project's Playwright drives.</summary>
    public const string InstallBrowser = "npx playwright install chromium";

    /// <summary>The extensions <c>playwright.config</c> may have, in the order they are looked for.</summary>
    private static readonly string[] ConfigExtensions = ["ts", "js", "mts", "mjs", "cts", "cjs"];

    /// <summary>
    /// The npm project in <paramref name="folder"/>, or <c>null</c> when there is no <c>package.json</c>
    /// there, or one that cannot be read. Only the folder itself is looked in.
    /// </summary>
    public static NodeProject? FindIn(string folder)
    {
        var manifest = Path.Combine(folder, "package.json");

        if (!File.Exists(manifest))
            return null;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifest), new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });

            var names = new HashSet<string>(StringComparer.Ordinal);

            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var list in new[] { "dependencies", "devDependencies", "optionalDependencies" })
                {
                    if (document.RootElement.TryGetProperty(list, out var each) && each.ValueKind == JsonValueKind.Object)
                        names.UnionWith(each.EnumerateObject().Select(p => p.Name));
                }
            }

            return new NodeProject(Path.GetFullPath(folder), names);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Whether the tests run on Playwright Test: <c>package.json</c> names <c>@playwright/test</c>.</summary>
    public bool UsesPlaywrightTest => Dependencies.Contains(PlaywrightTest);

    /// <summary>Whether <c>package.json</c> names <c>@cueline/e2e</c>.</summary>
    public bool DeclaresE2e => Dependencies.Contains(E2ePackage);

    /// <summary>The version of <paramref name="package"/> installed in <c>node_modules</c>, or <c>null</c> when it is not there.</summary>
    public string? Installed(string package)
    {
        var manifest = Path.Combine([Folder, "node_modules", .. package.Split('/'), "package.json"]);

        if (!File.Exists(manifest))
            return null;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifest));

            return document.RootElement.TryGetProperty("version", out var version) ? version.GetString() ?? "unknown" : "unknown";
        }
        catch (JsonException)
        {
            return "unknown";
        }
    }

    /// <summary>
    /// The Playwright the project's tests run on, as npm installed it: <c>playwright-core</c>, with the
    /// list of browser builds that version was made for. <c>null</c> before <c>npm install</c>.
    /// </summary>
    public PlaywrightDriver? Playwright() => PlaywrightDriver.ReadPackage(Path.Combine(Folder, "node_modules", "playwright-core"));

    /// <summary>
    /// Where the example story goes, relative to the project: in the tests folder
    /// <c>playwright.config</c> names (<c>tests</c> otherwise), named so its <c>testMatch</c> finds it.
    /// </summary>
    public string ExampleStory()
    {
        var config = ConfigExtensions
            .Select(e => Path.Combine(Folder, $"playwright.config.{e}"))
            .FirstOrDefault(File.Exists);
        var text = config is null ? string.Empty : File.ReadAllText(config);

        var folder = TestDir().Match(text) is { Success: true } dir ? dir.Groups["path"].Value.Replace('\\', '/') : string.Empty;

        while (folder.StartsWith("./", StringComparison.Ordinal))
            folder = folder[2..];

        folder = folder.Trim('/');

        // A tests folder outside the project, or written as a path from the root, is not one to guess at.
        if (folder is "." || folder.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(folder) || folder.Contains(':', StringComparison.Ordinal))
            folder = string.Empty;
        var suffix = TestMatch().Match(text) is { Success: true } match ? match.Groups["suffix"].Value : ".spec.ts";

        return $"{(folder.Length == 0 ? "tests" : folder)}/how-to-get-started{suffix}";
    }

    [GeneratedRegex(@"testDir\s*:\s*['""`](?<path>[^'""`]+)['""`]")]
    private static partial Regex TestDir();

    // Only a pattern that is a plain ending — '*.story.ts', '**/*.e2e.ts' — names how a story is called.
    [GeneratedRegex(@"testMatch\s*:\s*['""`](?:\*\*/)?\*(?<suffix>\.[A-Za-z0-9.]+\.[cm]?[tj]s)['""`]")]
    private static partial Regex TestMatch();
}

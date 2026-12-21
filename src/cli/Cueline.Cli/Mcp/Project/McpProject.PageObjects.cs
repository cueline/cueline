using System.Text.RegularExpressions;

namespace Cueline.Cli.Mcp;

internal sealed partial class McpProject
{
    /// <summary>Every project file inside the project.</summary>
    public IEnumerable<string> ProjectFiles() => Files(Root, "*.csproj");

    /// <summary>The files declaring a class or record of this name, in this namespace when one declares it.</summary>
    /// <param name="name">The class's own name.</param>
    /// <param name="fullName">Its name with the namespace, to tell two of the same name apart.</param>
    public IReadOnlyList<string> Declaring(string name, string? fullName)
    {
        var declaration = new Regex($@"\b(?:class|record|struct)\s+{Regex.Escape(name)}\b");
        var files = SourceFiles().Where(f => declaration.IsMatch(Read(f))).ToList();

        var space = fullName is not null && fullName.EndsWith("." + name, StringComparison.Ordinal)
            ? fullName[..^(name.Length + 1)]
            : null;

        if (space is null || files.Count <= 1)
            return files;

        var inNamespace = files.Where(f => Read(f).Contains($"namespace {space}", StringComparison.Ordinal)).ToList();

        return inNamespace.Count > 0 ? inNamespace : files;
    }

    /// <summary>
    /// The page objects of the project: classes that inherit <c>PlaywrightPageObject</c>, <c>SeleniumPageObject</c>
    /// or <c>DesktopObject</c>, classes handed an <c>ICamera</c>, and classes in a <c>Pages</c> folder that are
    /// not stories.
    /// </summary>
    public IReadOnlyList<PageObjectFile> PageObjects()
    {
        if (IsContract)
            return ScriptPageObjects();

        var found = new List<PageObjectFile>();

        foreach (var file in SourceFiles())
        {
            var text = Read(file);
            var inPages = file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(part => part.Equals("Pages", StringComparison.OrdinalIgnoreCase) || part.Equals("PageObjects", StringComparison.OrdinalIgnoreCase));

            foreach (Match declared in Declaration().Matches(text))
            {
                var name = declared.Groups["name"].Value;
                var bases = declared.Groups["bases"].Value;
                var parameters = declared.Groups["parameters"].Value;

                var style = Regex.IsMatch(bases, @"\b(?:Playwright|Selenium)PageObject\b|\bDesktopObject\b") ? "inheritance"
                    : Regex.IsMatch(parameters, @"\bICamera\b") || Regex.IsMatch(text, $@"\b{Regex.Escape(name)}\s*\([^)]*\bICamera\b") ? "composition"
                    : inPages && !Regex.IsMatch(bases, @"\b(?:Playwright|Selenium|Desktop)StoryTest\b") ? "page"
                    : null;

                if (style is not null)
                    found.Add(new PageObjectFile(name, Shown(file), style));
            }
        }

        return found;
    }

    /// <summary>
    /// The page objects of a TypeScript or JavaScript project: classes that extend a <c>PageObject</c>,
    /// classes whose constructor is handed the <c>Stage</c> or the <c>Camera</c>, and classes in a
    /// <c>pages</c> folder.
    /// </summary>
    private List<PageObjectFile> ScriptPageObjects()
    {
        var found = new List<PageObjectFile>();

        foreach (var file in SourceFiles())
        {
            var text = Read(file);
            var inPages = InPages(file);
            var classes = ScriptClass().Matches(text);

            for (var i = 0; i < classes.Count; i++)
            {
                var declared = classes[i];
                var end = i + 1 < classes.Count ? classes[i + 1].Index : text.Length;
                var body = text[declared.Index..end];
                var name = declared.Groups["name"].Value;

                var style = Regex.IsMatch(declared.Groups["base"].Value, @"\bPageObject\b") ? "inheritance"
                    : ScriptCamera().IsMatch(body) ? "composition"
                    : inPages ? "page"
                    : null;

                if (style is not null)
                    found.Add(new PageObjectFile(name, Shown(file), style));
            }
        }

        return found;
    }

    private static bool InPages(string file)
        => file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(part => part.Equals("Pages", StringComparison.OrdinalIgnoreCase) || part.Equals("PageObjects", StringComparison.OrdinalIgnoreCase)
                || part.Equals("page-objects", StringComparison.OrdinalIgnoreCase));
}

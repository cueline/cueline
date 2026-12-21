using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Cueline.Cli;

/// <summary>
/// A test project that already exists — the one Visual Studio's or <c>dotnet new</c>'s template made,
/// or one somebody has been writing tests in for years — read for what <c>cueline init</c> needs to
/// know before it adds Cueline to it, and changed in place, one package reference at a time.
/// <para>
/// The project file is somebody else's. It is edited as XML, not rewritten from a template: comments,
/// blank lines, the order of everything, the byte order mark and the line endings all stay as they
/// were, and the only lines that differ afterwards are the ones the plan names.
/// </para>
/// </summary>
internal sealed class TestProject
{
    private readonly XDocument _document;
    private readonly bool _byteOrderMark;
    private readonly string _newLine;
    private readonly bool _endsWithNewLine;

    private TestProject(string path, XDocument document, bool byteOrderMark, string newLine, bool endsWithNewLine)
    {
        Path = path;
        _document = document;
        _byteOrderMark = byteOrderMark;
        _newLine = newLine;
        _endsWithNewLine = endsWithNewLine;
    }

    /// <summary>The project file, in full.</summary>
    public string Path { get; }

    /// <summary>The folder the project file is in.</summary>
    public string Folder => System.IO.Path.GetDirectoryName(Path)!;

    /// <summary>The project file's name, without its folder.</summary>
    public string FileName => System.IO.Path.GetFileName(Path);

    private XNamespace Ns => _document.Root!.Name.Namespace;

    /// <summary>
    /// Reads a project file. Anything that is not an MSBuild project — a file that is not XML, or XML
    /// whose root is not <c>&lt;Project&gt;</c> — is said to be so, rather than half read.
    /// </summary>
    public static TestProject Open(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var full = System.IO.Path.GetFullPath(path);

        if (!File.Exists(full))
            throw new CuelineException($"There is no project file '{path}'.");

        var bytes = File.ReadAllBytes(full);
        var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var text = new UTF8Encoding(false).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));

        XDocument document;

        try
        {
            document = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException ex)
        {
            throw new CuelineException($"'{path}' is not a project file cueline init can read: {ex.Message}");
        }

        if (document.Root?.Name.LocalName != "Project")
            throw new CuelineException($"'{path}' is not an MSBuild project: its root is <{document.Root?.Name.LocalName}>, not <Project>.");

        return new TestProject(
            full, document, bom,
            text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n",
            text.EndsWith('\n'));
    }

    /// <summary>
    /// The one test project in a folder, or <c>null</c> when the folder has no project file at all or
    /// none of its project files is a test project. Only the folder itself is looked in, not the
    /// folders below it: <c>cueline init</c> run at the top of a repository makes a new project, as it
    /// always has.
    /// </summary>
    /// <exception cref="CuelineException">The folder has more than one test project.</exception>
    public static TestProject? FindIn(string folder)
    {
        if (!Directory.Exists(folder))
            return null;

        var tests = Directory.EnumerateFiles(folder, "*.csproj", SearchOption.TopDirectoryOnly)
            .Order(StringComparer.Ordinal)
            .Select(TryOpen)
            .OfType<TestProject>()
            .Where(p => p.Framework is not null)
            .ToList();

        return tests.Count switch
        {
            0 => null,
            1 => tests[0],
            _ => throw new CuelineException(
                $"'{folder}' has {tests.Count} test projects ({string.Join(", ", tests.Select(t => t.FileName))}). " +
                "Name the one to add Cueline to: cueline init --project <file.csproj>"),
        };
    }

    /// <summary>
    /// A project file, or <c>null</c> for one that cannot be read: looking for a test project, a broken
    /// file beside it is not one, and must not stop a new project being written as before.
    /// </summary>
    private static TestProject? TryOpen(string path)
    {
        try
        {
            return Open(path);
        }
        catch (CuelineException)
        {
            return null;
        }
    }

    /// <summary>Every package reference, as written: its id and its version, or <c>null</c> for none.</summary>
    public IReadOnlyList<(string Id, string? Version)> Packages =>
        [.. References().Select(r => ((string)r.Attribute("Include")!, VersionOf(r)))];

    /// <summary>The version of a package the project references, or <c>null</c> when it references none by that id.</summary>
    public string? VersionOf(string id) => Reference(id) is { } r ? VersionOf(r) : null;

    /// <summary>Whether the project references this package.</summary>
    public bool Has(string id) => Reference(id) is not null;

    /// <summary>The MSTest SDK the project is built with (<c>MSTest.Sdk/3.6.0</c>), or <c>null</c>.</summary>
    public string? MSTestSdk => ((string?)_document.Root!.Attribute("Sdk"))?.Split(';')
        .Select(s => s.Trim())
        .FirstOrDefault(s => s.StartsWith("MSTest.Sdk", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Which test framework the tests are written in, read from the package references, or
    /// <c>null</c> for a project that is not a test project.
    /// </summary>
    /// <exception cref="CuelineException">The project references more than one framework.</exception>
    public DetectedFramework? Framework
    {
        get
        {
            var found = new List<DetectedFramework>();

            if (Packages.FirstOrDefault(p => p.Id.StartsWith("xunit.v3", StringComparison.OrdinalIgnoreCase)) is { Id: not null } v3)
                found.Add(new(TestFramework.XUnit, XUnitGeneration.V3, v3.Id, v3.Version));
            else if (Packages.FirstOrDefault(p => p.Id.Equals("xunit", StringComparison.OrdinalIgnoreCase) || p.Id.Equals("xunit.core", StringComparison.OrdinalIgnoreCase)) is { Id: not null } v2)
                found.Add(new(TestFramework.XUnit, XUnitGeneration.V2, v2.Id, v2.Version));

            if (Packages.FirstOrDefault(p => p.Id.Equals("NUnit", StringComparison.OrdinalIgnoreCase)) is { Id: not null } nunit)
                found.Add(new(TestFramework.NUnit, null, nunit.Id, nunit.Version));

            if (MSTestSdk is { } sdk)
                found.Add(new(TestFramework.MSTest, null, "MSTest.Sdk", sdk.Contains('/', StringComparison.Ordinal) ? sdk[(sdk.IndexOf('/', StringComparison.Ordinal) + 1)..] : null));
            else if (Packages.FirstOrDefault(p => p.Id.Equals("MSTest", StringComparison.OrdinalIgnoreCase) || p.Id.Equals("MSTest.TestFramework", StringComparison.OrdinalIgnoreCase)) is { Id: not null } mstest)
                found.Add(new(TestFramework.MSTest, null, mstest.Id, mstest.Version));

            return found.Count switch
            {
                0 => null,
                1 => found[0],
                _ => throw new CuelineException(
                    $"{FileName} references more than one test framework ({string.Join(", ", found.Select(f => f.Package))}); " +
                    "cueline init cannot tell which one the stories should be written for."),
            };
        }
    }

    /// <summary>The frameworks the project builds for (<c>net10.0</c>), as written.</summary>
    public IReadOnlyList<string> TargetFrameworks =>
        Property("TargetFrameworks") is { } many
            ? [.. many.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)]
            : Property("TargetFramework") is { } one ? [one.Trim()] : [];

    /// <summary>The name of the assembly the build makes: <c>&lt;AssemblyName&gt;</c>, or the file's name.</summary>
    public string AssemblyName => Property("AssemblyName") is { } name && !name.Contains('$', StringComparison.Ordinal)
        ? name
        : System.IO.Path.GetFileNameWithoutExtension(Path);

    /// <summary>
    /// The namespace new files go in: <c>&lt;RootNamespace&gt;</c> when the project says it, and
    /// otherwise what MSBuild makes of the assembly name — every character an identifier cannot hold
    /// turned into an underscore.
    /// </summary>
    public string RootNamespace
    {
        get
        {
            if (Property("RootNamespace") is { } written && !written.Contains('$', StringComparison.Ordinal))
                return written;

            var parts = AssemblyName.Split('.')
                .Select(p => new string([.. p.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_')]))
                .Select(p => p.Length == 0 || char.IsDigit(p[0]) ? "_" + p : p);

            return string.Join('.', parts);
        }
    }

    /// <summary>Whether <c>&lt;ImplicitUsings&gt;</c> is on, so a new file can leave out <c>using System;</c>.</summary>
    public bool ImplicitUsings => Property("ImplicitUsings")?.Trim().ToLowerInvariant() is "enable" or "true";

    /// <summary>
    /// The <c>Directory.Packages.props</c> that keeps this project's versions, when the repository
    /// manages them centrally; <c>null</c> otherwise.
    /// </summary>
    public string? CentralPackages
    {
        get
        {
            // A reference with no version can only be resolved centrally; and a Directory.Packages.props
            // anywhere above is central management unless it says it is off — the switch itself is
            // often set in Directory.Build.props, out of sight.
            if (References().Any(r => VersionOf(r) is null))
                return Path;

            for (var folder = new DirectoryInfo(Folder); folder is not null; folder = folder.Parent)
            {
                var props = System.IO.Path.Combine(folder.FullName, "Directory.Packages.props");

                if (File.Exists(props))
                    return File.ReadAllText(props).Contains(">false</ManagePackageVersionsCentrally>", StringComparison.OrdinalIgnoreCase) ? null : props;
            }

            return string.Equals(Property("ManagePackageVersionsCentrally")?.Trim(), "true", StringComparison.OrdinalIgnoreCase) ? Path : null;
        }
    }

    /// <summary>Adds a package reference beside the others, indented like them.</summary>
    public void Add(string id, string version)
    {
        var element = new XElement(Ns + "PackageReference", new XAttribute("Include", id), new XAttribute("Version", version));

        // Only beside references every build sees: not in an ItemGroup with a Condition, a Choose or a Target.
        var references = References()
            .Where(r => r.Parent is { } group && group.Name == Ns + "ItemGroup" && group.Parent == _document.Root && group.Attribute("Condition") is null)
            .ToList();

        if (references.Count > 0)
        {
            var last = references.Where(r => r.Parent == references[0].Parent).Last();

            last.AddAfterSelf(new XText(IndentBefore(references[0], "    ")), element);

            return;
        }

        // No package reference anywhere: a group of its own, after the last thing in the project.
        var root = _document.Root!;
        var indent = root.Elements().FirstOrDefault() is { } first ? IndentBefore(first, "  ") : "\n  ";
        var unit = indent.TrimStart('\n');
        var group = new XElement(
            Ns + "ItemGroup",
            new XText(indent + unit), element, new XText(indent));

        if (root.Elements().LastOrDefault() is { } lastElement)
            lastElement.AddAfterSelf(new XText("\n" + indent), group);
        else
            root.Add(new XText(indent), group, new XText("\n"));
    }

    /// <summary>
    /// Points a package reference somewhere else — another package, another version, or both — in the
    /// same place in the file, so the change is one line.
    /// </summary>
    public void Change(string id, string newId, string version)
    {
        var reference = Reference(id) ?? throw new InvalidOperationException($"{FileName} has no reference to {id}.");

        reference.SetAttributeValue("Include", newId);

        if (reference.Element(Ns + "Version") is { } child)
            child.Value = version;
        else
            reference.SetAttributeValue("Version", version);
    }

    /// <summary>Writes the project file back, with its own byte order mark and line endings.</summary>
    public void Save()
    {
        var settings = new XmlWriterSettings
        {
            OmitXmlDeclaration = _document.Declaration is null,
            Encoding = new UTF8Encoding(false),
            NewLineHandling = NewLineHandling.None,
            Indent = false,
        };

        using var buffer = new MemoryStream();

        using (var writer = XmlWriter.Create(buffer, settings))
            _document.Save(writer);

        var text = new UTF8Encoding(false).GetString(buffer.ToArray())
            .ReplaceLineEndings("\n")
            .TrimEnd('\n');

        if (_endsWithNewLine)
            text += "\n";

        if (_newLine != "\n")
            text = text.Replace("\n", _newLine, StringComparison.Ordinal);

        File.WriteAllText(Path, text, new UTF8Encoding(_byteOrderMark));
    }

    private IEnumerable<XElement> References()
        => _document.Root!.Descendants(Ns + "PackageReference").Where(r => r.Attribute("Include") is not null);

    private XElement? Reference(string id)
        => References().FirstOrDefault(r => string.Equals((string)r.Attribute("Include")!, id, StringComparison.OrdinalIgnoreCase));

    private string? VersionOf(XElement reference)
        => (string?)reference.Attribute("Version") ?? reference.Element(Ns + "Version")?.Value;

    private string? Property(string name)
        => _document.Root!.Elements(Ns + "PropertyGroup").Elements(Ns + name).LastOrDefault()?.Value;

    /// <summary>The line break and indentation just before an element, or <paramref name="fallback"/> after a line break.</summary>
    private static string IndentBefore(XElement element, string fallback)
    {
        if (element.PreviousNode is XText { Value: var space } && string.IsNullOrWhiteSpace(space))
        {
            var normal = space.ReplaceLineEndings("\n");
            var at = normal.LastIndexOf('\n');

            return at >= 0 ? normal[at..] : "\n" + normal;
        }

        return "\n" + fallback;
    }

    /// <summary>
    /// The release part of a NuGet version — <c>4.0.2</c> of <c>4.0.2-pre.15</c> — or <c>null</c> for
    /// anything that is not a plain version: a range, a wildcard, an MSBuild property.
    /// </summary>
    public static Version? Release(string? version)
    {
        if (version is null)
            return null;

        var plain = version.Trim().Split('-', '+')[0];

        if (!plain.Contains('.', StringComparison.Ordinal))
            plain += ".0";

        return System.Version.TryParse(plain, out var parsed) ? parsed : null;
    }

    /// <summary>Whether a written version is a plain one, below <paramref name="floor"/>. Unknown is never below.</summary>
    public static bool Below(string? version, string floor)
        => Release(version) is { } release && release < Release(floor)!;

    /// <summary>
    /// The major version of .NET a target framework is (<c>10</c> of <c>net10.0-windows</c>), or
    /// <c>null</c> for one that is not .NET 5 or later — .NET Framework, .NET Standard, a property.
    /// </summary>
    public static int? DotNetMajor(string targetFramework)
    {
        ArgumentNullException.ThrowIfNull(targetFramework);

        var name = targetFramework.Trim().ToLowerInvariant();

        if (!name.StartsWith("net", StringComparison.Ordinal) || name.StartsWith("netstandard", StringComparison.Ordinal) || name.StartsWith("netcoreapp", StringComparison.Ordinal))
            return null;

        var digits = name[3..].Split('-')[0];

        return digits.Contains('.', StringComparison.Ordinal)
            && int.TryParse(digits.Split('.')[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
                ? major
                : null;
    }
}

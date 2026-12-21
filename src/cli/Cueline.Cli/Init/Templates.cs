using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Cueline.Cli;

/// <summary>What <c>cueline init</c> writes.</summary>
internal static partial class Templates
{
    public const string NamePlaceholder = "__NAME__";

    public const string VersionPlaceholder = "__VERSION__";

    /// <summary>The xUnit v3 package the xUnit project references, and its version.</summary>
    public const string XUnitV3Package = "xunit.v3.mtp-off";

    /// <inheritdoc cref="XUnitV3Package"/>
    public const string XUnitV3Version = "4.0.4";

    public const string XUnitRunnerVersion = "4.0.2";

    public const string NUnitVersion = "5.0.0";

    public const string NUnitAdapterVersion = "6.4.0";

    public const string MSTestVersion = "4.5.3";

    public const string TestSdkVersion = "18.13.0";

    /// <summary>
    /// The version of Selenium.WebDriver this Cueline.Selenium is built on: a project's own older
    /// reference is raised to it. Kept equal to Directory.Packages.props by a test, because the tool
    /// itself carries no Selenium to read it from.
    /// </summary>
    public const string SeleniumVersion = "4.55.0";

    /// <summary>The project file of a Playwright project for <paramref name="framework"/>.</summary>
    public static string Project(TestFramework framework) => ProjectFor(framework, BrowserDriver.Playwright, FilmTarget.Web);

    /// <summary>
    /// The project file: the one adapter for the framework, the driver and the target — it brings the rest
    /// of Cueline and the driver — and the framework's own test packages.
    /// <para>
    /// All three frameworks are on VSTest, like this repository's own examples: a plain <c>dotnet test</c>
    /// runs them without a global.json, so the scaffold works inside a repository that already has one.
    /// </para>
    /// </summary>
    public static string ProjectFor(TestFramework framework, BrowserDriver driver, FilmTarget target)
    {
        var adapter = Commands.AddingPlan.Adapter(framework, driver, target);
        var desktop = target == FilmTarget.Desktop;
        var windows = desktop
            ? "  <!--\n    Desktop stories play on Windows. EnableWindowsTargeting lets the project build elsewhere\n" +
              "    too, where it can be compiled but never played.\n  -->\n"
            : string.Empty;
        var why = new List<string>();

        if (driver == BrowserDriver.Selenium && !desktop)
            why.Add("Selenium WebDriver: the Chrome on this machine, its driver fetched by Selenium Manager on the first run.");

        if (framework == TestFramework.XUnit)
        {
            why.Add("xUnit v3 on VSTest (xunit.v3.mtp-off), so a plain 'dotnet test' runs it inside any repository, whatever its global.json says.");

            if (driver == BrowserDriver.Playwright || desktop)
                why.Add($"For Microsoft.Testing.Platform instead, see the {adapter} readme: cueline render plays both.");
        }

        var note = why.Count == 0 ? string.Empty : $"  <!--\n{Wrapped(string.Join(' ', why), "    ")}  -->\n";
        IEnumerable<(string Id, string Version)> packages =
        [
            (adapter, VersionPlaceholder),
            .. TestPackages(framework),
            ("Microsoft.NET.Test.Sdk", TestSdkVersion),
        ];

        return $"""
            <Project Sdk="Microsoft.NET.Sdk">

            {windows}  <PropertyGroup>
                <TargetFramework>{(desktop ? "net10.0-windows" : "net10.0")}</TargetFramework>
            {(desktop ? "    <EnableWindowsTargeting>true</EnableWindowsTargeting>\n" : string.Empty)}    <Nullable>enable</Nullable>
                <ImplicitUsings>enable</ImplicitUsings>
                <IsPackable>false</IsPackable>
                <RootNamespace>{NamePlaceholder}</RootNamespace>
              </PropertyGroup>

            {note}  <ItemGroup>
            {string.Concat(packages.Select(p => $"    <PackageReference Include=\"{p.Id}\" Version=\"{p.Version}\" />\n"))}  </ItemGroup>

            </Project>

            """.ReplaceLineEndings("\n");
    }

    /// <summary>The packages a framework's tests run on, besides Microsoft.NET.Test.Sdk.</summary>
    private static (string Id, string Version)[] TestPackages(TestFramework framework) => framework switch
    {
        TestFramework.NUnit => [("NUnit", NUnitVersion), ("NUnit3TestAdapter", NUnitAdapterVersion)],
        TestFramework.MSTest => [("MSTest.TestFramework", MSTestVersion), ("MSTest.TestAdapter", MSTestVersion)],
        _ => [(XUnitV3Package, XUnitV3Version), ("xunit.runner.visualstudio", XUnitRunnerVersion)],
    };

    /// <summary>Words broken into lines of at most 92 characters, each starting with <paramref name="indent"/>.</summary>
    private static string Wrapped(string words, string indent)
    {
        var text = new StringBuilder();
        var line = new StringBuilder();

        foreach (var word in words.Split(' '))
        {
            if (line.Length > 0 && indent.Length + line.Length + 1 + word.Length > 92)
            {
                text.Append(indent).Append(line).Append('\n');
                line.Clear();
            }

            line.Append(line.Length > 0 ? " " : string.Empty).Append(word);
        }

        return text.Append(indent).Append(line).Append('\n').ToString();
    }

    /// <summary>The usings, the note and the attribute of a story, which differ by framework and adapter.</summary>
    /// <param name="framework">The test framework.</param>
    /// <param name="adapter">The adapter's namespace: <c>Cueline.Playwright</c>, <c>Cueline.Selenium</c> or <c>Cueline.Desktop</c>.</param>
    /// <param name="baseClass">The story's base class, which xUnit finds the test in.</param>
    public static (string Usings, string Note, string Attribute) StoryParts(TestFramework framework, string adapter, string baseClass)
    {
        var (suffix, frameworkUsing, attribute) = framework switch
        {
            TestFramework.NUnit => ("NUnit", "NUnit.Framework", "TestFixture"),
            TestFramework.MSTest => ("MSTest", "Microsoft.VisualStudio.TestTools.UnitTesting", "TestClass"),
            _ => ("XUnit", null, null),
        };

        // A desktop story names the adapter's base namespace too: its window objects live there.
        var usings = (adapter == "Cueline.Desktop" ? $"using {adapter};\n" : string.Empty) + $"using {adapter}.{suffix};\n"
            + (frameworkUsing is null ? string.Empty : $"\nusing {frameworkUsing};\n");
        var note = attribute is null
            ? $"/// <para>\n/// No attribute either: xUnit finds the test this class inherits from <c>{baseClass}</c>.\n/// </para>\n"
            : $"/// <para>\n/// <c>[{attribute}]</c> is {suffix}'s, not Cueline's, and it has to be here: {suffix} will not\n" +
              "/// pick up a class whose only test method is inherited from another assembly.\n/// </para>\n";

        return (usings, note, attribute is null ? string.Empty : $"[{attribute}]\n");
    }

    private static readonly JsonSerializerOptions Writing = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Json(string value) => JsonSerializer.Serialize(value, Writing);
}

namespace Cueline.Cli.Commands;

/// <summary>
/// What adding Cueline to a test project changes in its project file — worked out before anything is
/// asked or written, so a project that cannot take Cueline is said to be so before the first question.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="Found">The test framework it is written in.</param>
/// <param name="Switch">The changes its test framework needs before Cueline's adapter runs on it — asked about.</param>
/// <param name="Why">Why those are needed, in plain words; empty when there are none.</param>
/// <param name="Additions">The references Cueline itself needs.</param>
/// <param name="Kept">References already there that stay as they are, one line each.</param>
internal sealed record AddingPlan(
    TestProject Project,
    DetectedFramework Found,
    IReadOnlyList<PackageChange> Switch,
    string Why,
    IReadOnlyList<PackageChange> Additions,
    IReadOnlyList<string> Kept)
{
    /// <summary>The adapter package for each framework, and for a desktop story its desktop adapter.</summary>
    public static string Adapter(TestFramework framework, BrowserDriver driver = BrowserDriver.Playwright, FilmTarget target = FilmTarget.Web) => (target, framework, driver) switch
    {
        (FilmTarget.Desktop, TestFramework.NUnit, _) => "Cueline.Desktop.NUnit",
        (FilmTarget.Desktop, TestFramework.MSTest, _) => "Cueline.Desktop.MSTest",
        (FilmTarget.Desktop, _, _) => "Cueline.Desktop.XUnit",
        (_, TestFramework.NUnit, BrowserDriver.Selenium) => "Cueline.Selenium.NUnit",
        (_, TestFramework.MSTest, BrowserDriver.Selenium) => "Cueline.Selenium.MSTest",
        (_, _, BrowserDriver.Selenium) => "Cueline.Selenium.XUnit",
        (_, TestFramework.NUnit, _) => "Cueline.Playwright.NUnit",
        (_, TestFramework.MSTest, _) => "Cueline.Playwright.MSTest",
        _ => "Cueline.Playwright.XUnit",
    };

    /// <summary>
    /// The packages Cueline itself adds: the driver and the framework's adapter for Playwright; for
    /// Selenium its framework adapter alone, which brings Cueline.Selenium and never Playwright; for a
    /// desktop story the desktop adapter alone, which brings Cueline.Desktop and drives no browser —
    /// the one reference a project <c>cueline init --target desktop</c> makes has too.
    /// </summary>
    public static IReadOnlyList<string> Packages(TestFramework framework, BrowserDriver driver = BrowserDriver.Playwright, FilmTarget target = FilmTarget.Web)
        => target == FilmTarget.Desktop || driver == BrowserDriver.Selenium
            ? [Adapter(framework, driver, target)]
            : ["Cueline.Playwright", Adapter(framework)];

    /// <summary>
    /// Whether the project could take a desktop story as it stands: on any framework, and built for
    /// Windows on .NET 10 or later only — the one case where the wizard asks what it will film.
    /// </summary>
    public static bool CanFilmDesktop(TestProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        var frameworks = project.TargetFrameworks.Where(t => !t.Contains('$', StringComparison.Ordinal)).ToList();

        return project.Framework is not null
            && frameworks.Count > 0
            && frameworks.All(ForWindows);
    }

    /// <summary>Whether a target framework is .NET 10 or later for Windows: <c>net10.0-windows</c>, <c>net10.0-windows10.0.19041.0</c>.</summary>
    private static bool ForWindows(string targetFramework)
        => (TestProject.DotNetMajor(targetFramework) ?? 0) >= 10
            && targetFramework.Trim().Split('-', 2) is [_, var platform]
            && platform.StartsWith("windows", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Works out the plan, or says why there is none: a framework older than .NET 10, versions kept
    /// centrally, or packages built for xUnit v2 that have no one-line replacement.
    /// </summary>
    /// <param name="project">The project Cueline is added to.</param>
    /// <param name="cueline">The version of Cueline to reference: the tool's own.</param>
    /// <param name="playwright">The version of Playwright that version of Cueline is built on.</param>
    /// <param name="driver">What drives the browser: Playwright, or Selenium.</param>
    /// <param name="target">What the stories film: the web, or a Windows desktop application.</param>
    /// <exception cref="CuelineException">Why Cueline cannot be added as things stand, and what to do.</exception>
    public static AddingPlan For(TestProject project, string cueline, string playwright, BrowserDriver driver = BrowserDriver.Playwright, FilmTarget target = FilmTarget.Web)
    {
        ArgumentNullException.ThrowIfNull(project);

        var found = project.Framework
            ?? throw new CuelineException($"{project.FileName} is not a test project: it references none of xUnit, NUnit or MSTest. Add Cueline to a test project, or run cueline init in an empty folder to make one.");

        if (target == FilmTarget.Desktop)
            return ForDesktop(project, found, cueline, driver);

        var packages = Packages(found.Framework, driver);

        var old = project.TargetFrameworks
            .Where(t => !t.Contains('$', StringComparison.Ordinal) && (TestProject.DotNetMajor(t) ?? 0) < 10)
            .ToList();

        if (old.Count > 0)
            throw new CuelineException(
                $"Cueline runs on .NET 10 or later, and {project.FileName} targets {string.Join(", ", old)}. " +
                "Change <TargetFramework> to net10.0 (or later) and run cueline init again.");

        RefuseCentral(project, packages, cueline);

        var (change, why) = SwitchFor(project, found, Adapter(found.Framework, driver));
        var (additions, kept) = OwnReferences(project, packages, cueline);

        // Selenium comes with Cueline.Selenium, as Playwright does with Cueline.Playwright, and an older
        // reference of the project's own would stop the restore the same way (NU1605). Playwright is
        // none of a Selenium project's business, so it is not mentioned there at all.
        if (driver == BrowserDriver.Selenium)
        {
            if (project.VersionOf("Selenium.WebDriver") is { } selenium)
            {
                if (TestProject.Below(selenium, Templates.SeleniumVersion))
                    additions.Add(new PackageChange("Selenium.WebDriver", selenium, "Selenium.WebDriver", Templates.SeleniumVersion));
                else
                    kept.Add($"= Selenium.WebDriver {selenium} is already referenced");
            }
            else
            {
                kept.Add($"= Selenium.WebDriver {Templates.SeleniumVersion} comes with Cueline; nothing to add");
            }

            return new AddingPlan(project, found, change, why, additions, kept);
        }

        // Playwright comes with Cueline. A reference of the project's own that asks for an older one
        // would stop the restore (NU1605, a downgrade), so it is raised to the one Cueline is built on.
        if (project.VersionOf("Microsoft.Playwright") is { } own)
        {
            if (TestProject.Below(own, playwright))
                additions.Add(new PackageChange("Microsoft.Playwright", own, "Microsoft.Playwright", playwright));
            else
                kept.Add($"= Microsoft.Playwright {own} is already referenced");
        }
        else
        {
            kept.Add($"= Microsoft.Playwright {playwright} comes with Cueline; nothing to add");
        }

        return new AddingPlan(project, found, change, why, additions, kept);
    }

    /// <summary>Every change, the switch first.</summary>
    public IEnumerable<PackageChange> Changes => Switch.Concat(Additions);

    /// <summary>
    /// The plan for a desktop story: the desktop adapter alone — no browser, so neither Playwright nor
    /// Selenium is mentioned — on any test framework, in a project built for Windows on .NET 10.
    /// </summary>
    private static AddingPlan ForDesktop(TestProject project, DetectedFramework found, string cueline, BrowserDriver driver)
    {
        if (driver == BrowserDriver.Selenium)
            throw new CuelineException("--driver selenium is for web stories; a desktop story drives no browser. Leave --driver out, or use --target web.");

        var notForWindows = project.TargetFrameworks
            .Where(t => !t.Contains('$', StringComparison.Ordinal) && !ForWindows(t))
            .ToList();

        if (notForWindows.Count > 0)
            throw new CuelineException(
                $"Desktop stories play on Windows, on .NET 10 or later, and {project.FileName} targets {string.Join(", ", notForWindows)}. " +
                "Change <TargetFramework> to net10.0-windows (add <EnableWindowsTargeting>true</EnableWindowsTargeting> beside it if the project " +
                "also has to build off Windows) and run cueline init --target desktop again.");

        var adapter = Adapter(found.Framework, driver, FilmTarget.Desktop);
        string[] packages = [adapter];

        RefuseCentral(project, packages, cueline);

        var (change, why) = SwitchFor(project, found, adapter);
        var (additions, kept) = OwnReferences(project, packages, cueline);

        return new AddingPlan(project, found, change, why, additions, kept);
    }

    private static void RefuseCentral(TestProject project, IReadOnlyList<string> packages, string cueline)
    {
        if (project.CentralPackages is { } central)
            throw new CuelineException(
                $"{project.FileName} keeps its package versions centrally, in {central}, and cueline init does not edit that file. " +
                $"Add {string.Join(" and ", packages.Select(p => $"<PackageVersion Include=\"{p}\" Version=\"{cueline}\" />"))} there, " +
                $"{string.Join(" and ", packages.Select(p => $"<PackageReference Include=\"{p}\" />"))} to the project, then run cueline init again.");
    }

    /// <summary>Cueline's own references: added, raised to this version, or kept when already there at it.</summary>
    private static (List<PackageChange> Additions, List<string> Kept) OwnReferences(TestProject project, IReadOnlyList<string> packages, string cueline)
    {
        var additions = new List<PackageChange>();
        var kept = new List<string>();

        foreach (var id in packages)
        {
            var there = project.VersionOf(id);

            if (there is not null && TestProject.Below(there, cueline))
                additions.Add(new PackageChange(id, there, id, cueline));
            else if (there is not null)
                kept.Add($"= {id} {there} is already referenced");
            else
                additions.Add(new PackageChange(null, null, id, cueline));
        }

        return (additions, kept);
    }

    private static (List<PackageChange> Change, string Why) SwitchFor(TestProject project, DetectedFramework found, string adapter)
        => (found.Framework, found.XUnit) switch
        {
            (TestFramework.XUnit, XUnitGeneration.V2) => FromXUnitV2(project, found, adapter),
            (TestFramework.XUnit, _) when TestProject.Below(found.Version, "3.0.0") => ToXUnitV3Latest(project, found, adapter),
            (TestFramework.NUnit, _) when TestProject.Below(found.Version, "4.0.0") => ToNUnit4(project, found, adapter),
            (TestFramework.MSTest, _) when found.Package == "MSTest.Sdk" => OnMSTestSdk(project, found, adapter),
            (TestFramework.MSTest, _) when TestProject.Below(found.Version, "4.0.0") => ToMSTest4(project, found, adapter),
            _ => ([], string.Empty),
        };

    /// <summary>From xUnit v2 to v3: xunit swapped for xunit.v3, unless other v2 packages would be left behind.</summary>
    private static (List<PackageChange> Change, string Why) FromXUnitV2(TestProject project, DetectedFramework found, string adapter)
    {
        var change = new List<PackageChange>();

        // The packages of xUnit v2 that have no one-line replacement: switching xunit alone
        // would leave them asking for v2, and the project would not build.
        var stranded = project.Packages
            .Select(p => p.Id)
            .Where(id => !string.Equals(id, found.Package, StringComparison.OrdinalIgnoreCase)
                && id.Contains("xunit", StringComparison.OrdinalIgnoreCase)
                && !id.Equals("xunit.runner.visualstudio", StringComparison.OrdinalIgnoreCase)
                && !id.Equals("xunit.analyzers", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (stranded.Count > 0)
            throw new CuelineException(
                $"{adapter} needs xUnit v3, and {project.FileName} is on {found}. It also references " +
                $"{string.Join(", ", stranded)}, built for v2, which cueline init cannot switch on its own. " +
                "Move the project to xUnit v3 by hand (https://xunit.net/docs/getting-started/v3/migration), then run cueline init again.");

        change.Add(new PackageChange(found.Package, found.Version, Templates.XUnitV3Package, Templates.XUnitV3Version));
        Runner(project, change);

        return (change,
            $"{adapter} needs xUnit v3, and {project.FileName} is on {found} — which is what Visual Studio's " +
            "and dotnet new's xUnit template still gives. [Fact], [Theory] and Assert stay as they are; code that uses " +
            "ITestOutputHelper needs 'using Xunit;' instead of 'using Xunit.Abstractions;', and IAsyncLifetime returns " +
            "ValueTask instead of Task (https://xunit.net/docs/getting-started/v3/migration). Switching changes this in the project file:");
    }

    /// <summary>From an xUnit v3 before 3.0 to the version the adapter is built on.</summary>
    private static (List<PackageChange> Change, string Why) ToXUnitV3Latest(TestProject project, DetectedFramework found, string adapter)
    {
        var change = new List<PackageChange>();

        foreach (var (id, version) in project.Packages.Where(p => p.Id.StartsWith("xunit.v3", StringComparison.OrdinalIgnoreCase)))
            change.Add(new PackageChange(id, version, id, Templates.XUnitV3Version));

        Runner(project, change);

        return (change, $"{adapter} needs xUnit v3 3.0 or later, and {project.FileName} is on {found}. Switching changes this in the project file:");
    }

    /// <summary>From NUnit 3 to NUnit 4, with its adapter.</summary>
    private static (List<PackageChange> Change, string Why) ToNUnit4(TestProject project, DetectedFramework found, string adapter)
    {
        List<PackageChange> change = [new PackageChange(found.Package, found.Version, found.Package, Templates.NUnitVersion)];

        if (project.VersionOf("NUnit3TestAdapter") is { } runner && TestProject.Below(runner, Templates.NUnitAdapterVersion))
            change.Add(new PackageChange("NUnit3TestAdapter", runner, "NUnit3TestAdapter", Templates.NUnitAdapterVersion));

        return (change,
            $"{adapter} needs NUnit 4 or later, and {project.FileName} is on {found}. From NUnit 4 on, the classic " +
            "asserts are called ClassicAssert.AreEqual (namespace NUnit.Framework.Legacy) instead of Assert.AreEqual, " +
            "so older tests may need that change; Assert.That stays as it is. Switching changes this in the project file:");
    }

    /// <summary>MSTest.Sdk names its version in the Sdk attribute, which cueline init does not rewrite: nothing to switch, or a refusal.</summary>
    private static (List<PackageChange> Change, string Why) OnMSTestSdk(TestProject project, DetectedFramework found, string adapter)
    {
        if (TestProject.Below(found.Version, "4.0.0"))
            throw new CuelineException(
                $"{adapter} needs MSTest 4 or later, and {project.FileName} is built with MSTest.Sdk/{found.Version}. " +
                $"Change Sdk=\"MSTest.Sdk/{found.Version}\" to Sdk=\"MSTest.Sdk/{Templates.MSTestVersion}\" and run cueline init again.");

        return ([], string.Empty);
    }

    /// <summary>From MSTest 3 to MSTest 4, every MSTest package.</summary>
    private static (List<PackageChange> Change, string Why) ToMSTest4(TestProject project, DetectedFramework found, string adapter)
    {
        var change = new List<PackageChange>();

        foreach (var (id, version) in project.Packages.Where(p => p.Id.Equals("MSTest", StringComparison.OrdinalIgnoreCase)
            || p.Id.Equals("MSTest.TestFramework", StringComparison.OrdinalIgnoreCase)
            || p.Id.Equals("MSTest.TestAdapter", StringComparison.OrdinalIgnoreCase)))
            change.Add(new PackageChange(id, version, id, Templates.MSTestVersion));

        return (change,
            $"{adapter} needs MSTest 4 or later, and {project.FileName} is on {found}: MSTest 4 moved its attributes, " +
            "and a story built for one would not be found by the other. Switching changes this in the project file:");
    }

    /// <summary>xUnit v3 is not found by xunit.runner.visualstudio before 3.0.</summary>
    private static void Runner(TestProject project, List<PackageChange> change)
    {
        if (project.VersionOf("xunit.runner.visualstudio") is { } runner && TestProject.Below(runner, "3.0.0"))
            change.Add(new PackageChange("xunit.runner.visualstudio", runner, "xunit.runner.visualstudio", Templates.XUnitRunnerVersion));
    }
}

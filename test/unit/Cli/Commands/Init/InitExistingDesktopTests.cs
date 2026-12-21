using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// <c>cueline init --target desktop</c> in a test project that is already there: Cueline's desktop
/// setup is added to it, the way the web setup is, instead of the run being refused.
/// </summary>
public sealed class InitExistingDesktopTests : IDisposable
{
    /// <summary>An NUnit project built for Windows, the shape a desktop test project has.</summary>
    private const string WindowsNUnit = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0-windows</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.0.0" />
            <PackageReference Include="NUnit" Version="4.3.2" />
            <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
          </ItemGroup>

        </Project>

        """;

    /// <summary>An MSTest project built for Windows: there is no desktop adapter for MSTest.</summary>
    private const string WindowsMSTest = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0-windows</TargetFramework>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="MSTest" Version="4.0.1" />
          </ItemGroup>

        </Project>

        """;

    private readonly TempFolder root = new();

    /// <summary>
    /// Why: a desktop project gets the one reference a new desktop project has — the desktop adapter
    /// of its framework — and nothing of a browser: no Cueline.Playwright, no Playwright, no Selenium.
    /// </summary>
    [Fact]
    public void An_nunit_project_gets_the_desktop_adapter_and_nothing_of_a_browser()
    {
        var folder = Folder("Calc.Tests");
        var csproj = Path.Combine(folder, "Calc.Tests.csproj");

        File.WriteAllText(csproj, WindowsNUnit);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(output), target: "desktop"));

        var text = File.ReadAllText(csproj);
        var said = output.ToString();

        Assert.Contains($"<PackageReference Include=\"Cueline.Desktop.NUnit\" Version=\"{PackageVersion.Current}\" />", text);
        Assert.Contains("<PackageReference Include=\"NUnit\" Version=\"4.3.2\" />", text);
        Assert.DoesNotContain("Playwright", text);
        Assert.DoesNotContain("Selenium", text);
        Assert.DoesNotContain("Playwright", said);
        Assert.DoesNotContain("install browsers", said);
        Assert.Contains("cueline install ffmpeg", said);
        Assert.Contains("cueline render bin/Debug/net10.0-windows/Calc.Tests.dll how-to-get-started", said);
        Assert.Contains("(Cueline.Desktop.NUnit ", said);
    }

    /// <summary>
    /// Why: the switch from xUnit v2 — what Visual Studio's template still gives — is the same for a
    /// desktop story as for a web one; only the adapter added after it differs.
    /// </summary>
    [Fact]
    public void An_xunit_v2_project_is_switched_to_v3_and_gets_the_desktop_adapter()
    {
        var folder = Folder("v2");
        var csproj = Path.Combine(folder, "Desk.csproj");

        File.WriteAllText(csproj, InitExistingTests.DotnetNewXunit.Replace("net10.0", "net10.0-windows", StringComparison.Ordinal));

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(output), target: "desktop"));

        var text = File.ReadAllText(csproj);

        Assert.Contains("Cueline.Desktop.XUnit needs xUnit v3", output.ToString());
        Assert.Contains("~ xunit 2.9.3 -> xunit.v3.mtp-off 4.0.4", output.ToString());
        Assert.Contains($"\"{Templates.XUnitV3Package}\" Version=\"{Templates.XUnitV3Version}\"", text);
        Assert.Contains("\"Cueline.Desktop.XUnit\"", text);
        Assert.DoesNotContain("Cueline.Playwright", text);
    }

    /// <summary>
    /// Why: NUnit 3 is switched to the NUnit the desktop template uses, as for a web story, and the
    /// reason names the desktop adapter it is for.
    /// </summary>
    [Fact]
    public void An_nunit_3_project_is_switched_for_the_desktop_adapter()
    {
        var folder = Folder("nunit3");
        var csproj = Path.Combine(folder, "Old.csproj");

        File.WriteAllText(csproj, WindowsNUnit.Replace("4.3.2", "3.14.0", StringComparison.Ordinal));

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(output), target: "desktop", flags: new InitFlags { Example = false }));

        Assert.Contains("Cueline.Desktop.NUnit needs NUnit 4", output.ToString());
        Assert.Contains($"<PackageReference Include=\"NUnit\" Version=\"{Templates.NUnitVersion}\" />", File.ReadAllText(csproj));
    }

    /// <summary>
    /// Why: the example is a story and a main window for the project's own application, in Films/ and
    /// in the project's own namespace, written for the project's framework; with no program given yet,
    /// the story says where Launch goes.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_example_is_a_window_of_your_own_in_the_projects_namespace()
    {
        var folder = Folder("Calc.Tests");

        File.WriteAllText(Path.Combine(folder, "Calc.Tests.csproj"), WindowsNUnit);

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(new StringWriter()), target: "desktop"));

        var story = File.ReadAllText(Path.Combine(folder, "Films", "HowToGetStarted.cs"));
        var window = File.ReadAllText(Path.Combine(folder, "Films", "MainWindow.cs"));

        Assert.Contains("namespace Calc.Tests.Films;", story);
        Assert.Contains("using Cueline.Desktop.NUnit;", story);
        Assert.Contains("[TestFixture]\npublic sealed class HowToGetStarted : DesktopStoryTest", story);
        Assert.Contains("protected override DesktopOptions Options => new();", story);
        Assert.Contains("set Launch to your application", story);
        Assert.DoesNotContain("using Calc.Tests", story);
        Assert.Contains("namespace Calc.Tests.Films;", window);
        Assert.Contains("public sealed class MainWindow", window);
        Assert.DoesNotContain("__", story + window);
        Assert.False(File.Exists(Path.Combine(folder, "Films", "StartPage.cs")));
    }

    /// <summary>
    /// Why: what cannot take a desktop story is said so in a sentence that says what to change — and
    /// nothing is changed: a project not built for Windows; and
    /// --driver, which names a browser library a desktop story does not use.
    /// </summary>
    [Fact]
    public void Refuses_a_project_not_for_windows_and_a_driver_and_changes_nothing()
    {
        var web = Folder("web");
        var plain = WindowsNUnit.Replace("net10.0-windows", "net10.0", StringComparison.Ordinal);

        File.WriteAllText(Path.Combine(web, "W.csproj"), plain);

        var refused = Assert.Throws<CuelineException>(() => Init.Start(web, null, null, null, yes: true, Quiet(new StringWriter()), target: "desktop"));

        Assert.Contains("targets net10.0.", refused.Message);
        Assert.Contains("Change <TargetFramework> to net10.0-windows", refused.Message);
        Assert.Equal(plain, File.ReadAllText(Path.Combine(web, "W.csproj")));
        Assert.Single(Directory.EnumerateFileSystemEntries(web));

        var driver = Folder("driver");

        File.WriteAllText(Path.Combine(driver, "D.csproj"), WindowsNUnit);

        refused = Assert.Throws<CuelineException>(() => Init.Start(
            driver, null, null, null, yes: true, Quiet(new StringWriter()), target: "desktop", flags: new InitFlags { Driver = "playwright" }));

        Assert.Contains("--driver playwright is for web stories", refused.Message);
        Assert.Equal(WindowsNUnit, File.ReadAllText(Path.Combine(driver, "D.csproj")));
        Assert.Single(Directory.EnumerateFileSystemEntries(driver));
    }

    /// <summary>
    /// Why: --dry-run shows the desktop plan line by line and changes nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_dry_run_shows_the_desktop_plan_and_changes_nothing()
    {
        var folder = Folder("dry");

        File.WriteAllText(Path.Combine(folder, "Dry.csproj"), WindowsNUnit);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: false, Quiet(output), target: "desktop", flags: new InitFlags { DryRun = true }));

        var said = output.ToString();

        Assert.Equal(WindowsNUnit, File.ReadAllText(Path.Combine(folder, "Dry.csproj")));
        Assert.Single(Directory.EnumerateFileSystemEntries(folder));
        Assert.Contains("+ Cueline.Desktop.NUnit ", said);
        Assert.DoesNotContain("Playwright", said);
        Assert.Contains("+ Films/HowToGetStarted.cs", said);
        Assert.Contains("+ Films/MainWindow.cs", said);
        Assert.Contains("Dry run: nothing was changed.", said);
    }

    /// <summary>
    /// Why: at a keyboard, a project built for Windows could film either, so it is asked; choosing the
    /// desktop asks for the program to start and never which library drives the browser.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void At_a_keyboard_a_windows_project_is_asked_what_it_films_and_the_desktop_asks_for_a_program()
    {
        var folder = Folder("keyboard");

        File.WriteAllText(Path.Combine(folder, "K.csproj"), WindowsNUnit);

        var output = new StringWriter();
        var exit = Init.Start(folder, null, null, null, yes: false, Keyboard(output, "desktop\n" + string.Concat(Enumerable.Repeat("\n", 20))));
        var said = output.ToString();

        Assert.Equal(0, exit);
        Assert.Contains("What will you film?", said);
        Assert.Contains("Program to start", said);
        Assert.DoesNotContain(Drivers.Question, said);
        Assert.Contains("a first look at your application's window", said);
        Assert.Contains("\"Cueline.Desktop.NUnit\"", File.ReadAllText(Path.Combine(folder, "K.csproj")));
        Assert.True(File.Exists(Path.Combine(folder, "Films", "MainWindow.cs")));
    }

    private static Terminal Quiet(TextWriter output) => InitTerminal.Quiet(output);

    private static Terminal Keyboard(TextWriter output, string answers) => InitTerminal.Keyboard(output, answers);

    private string Folder(string name) => root.Folder(name);

    public void Dispose() => root.Dispose();
}

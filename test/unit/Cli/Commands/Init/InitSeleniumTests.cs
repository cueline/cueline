using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Installers;

namespace Cueline.Tests;

public sealed class InitSeleniumTests : IDisposable
{
    private const string XunitV3 = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="xunit.v3.mtp-off" Version="4.0.4" />
            <PackageReference Include="xunit.runner.visualstudio" Version="4.0.1" />
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
          </ItemGroup>

        </Project>
        """;

    private const string NUnit4 = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="NUnit" Version="4.3.2" />
            <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
          </ItemGroup>

        </Project>
        """;

    private readonly TempFolder root = new();

    /// <summary>
    /// Why: cueline init must make a Selenium project too, not only a Playwright one. --driver selenium
    /// writes the Selenium adapter alone — no Playwright package, no 'cueline install browsers' — and
    /// the story on SeleniumStoryTest and SeleniumPageObject.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_new_project_on_selenium_references_no_playwright()
    {
        var folder = Folder("new");
        var output = new StringWriter();

        Assert.Equal(0, Init.Run(folder, output: output, flags: new InitFlags { Driver = "selenium" }));

        var project = File.ReadAllText(Path.Combine(folder, "New.csproj"));
        var story = File.ReadAllText(Path.Combine(folder, "Stories", "HowToGetStarted.cs"));
        var page = File.ReadAllText(Path.Combine(folder, "Pages", "StartPage.cs"));

        Assert.Contains("\"Cueline.Selenium.XUnit\"", project);
        Assert.DoesNotContain("Playwright", project);
        Assert.Contains("public sealed class HowToGetStarted : SeleniumStoryTest", story);
        Assert.Contains("private StartPage Start => new(Stage);", story);
        Assert.Contains("using Cueline.Selenium.XUnit;", story);
        Assert.DoesNotContain("Playwright", story);
        Assert.Contains("StartPage(ISeleniumStage stage) : SeleniumPageObject(stage)", page);
        Assert.Contains("By.TagName(\"body\")", page);
        Assert.DoesNotContain("install browsers", output.ToString());
        Assert.DoesNotContain("Playwright", File.ReadAllText(Path.Combine(folder, "README.md")));
    }

    /// <summary>
    /// Why: the configuration does not depend on the driver — the same cueline.json for Playwright and
    /// Selenium, so a project can change driver without touching its settings.
    /// </summary>
    [Fact]
    public void The_configuration_is_the_same_for_both_drivers()
    {
        var playwright = Folder("same-p");
        var selenium = Folder("same-s");

        Init.Run(playwright, output: new StringWriter());
        Init.Run(selenium, output: new StringWriter(), flags: new InitFlags { Driver = "selenium" });

        Assert.Equal(
            File.ReadAllText(Path.Combine(playwright, ProjectRoot.MarkerFileName)),
            File.ReadAllText(Path.Combine(selenium, ProjectRoot.MarkerFileName)));
    }

    /// <summary>
    /// Why: a driver nobody knows is a typo, and a typo should cost a retyped command, not a project
    /// made with the wrong browser.
    /// </summary>
    [Fact]
    public void An_unknown_driver_is_refused()
    {
        var folder = Folder("unknown");

        Assert.Throws<CuelineException>(() => Init.Run(folder, output: new StringWriter(), flags: new InitFlags { Driver = "cypress" }));
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));
    }

    /// <summary>
    /// Why: at a keyboard, adding Cueline asks which library drives the browser first — before the
    /// languages — with Playwright suggested; "selenium" adds the Selenium adapter and an example on
    /// SeleniumStoryTest, and nothing of Playwright.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void At_a_keyboard_adding_asks_for_the_driver_before_the_languages()
    {
        var folder = Folder("keyboard");

        File.WriteAllText(Path.Combine(folder, "Shop.Tests.csproj"), XunitV3);

        var output = new StringWriter();
        var exit = Init.Start(folder, null, null, null, yes: false, Keyboard(output, "selenium\n" + string.Concat(Enumerable.Repeat("\n", 20))));
        var said = output.ToString();
        var project = File.ReadAllText(Path.Combine(folder, "Shop.Tests.csproj"));

        Assert.Equal(0, exit);
        Assert.Contains("Which library drives the browser", said);
        Assert.Contains("[playwright]", said);
        Assert.True(said.IndexOf("Which library drives the browser", StringComparison.Ordinal) < said.IndexOf("Languages", StringComparison.Ordinal));
        Assert.Contains("\"Cueline.Selenium.XUnit\"", project);
        Assert.DoesNotContain("Playwright", project);
        Assert.Contains(": SeleniumStoryTest", File.ReadAllText(Path.Combine(folder, "Films", "HowToGetStarted.cs")));
        Assert.Contains(": SeleniumPageObject", File.ReadAllText(Path.Combine(folder, "Films", "StartPage.cs")));
    }

    /// <summary>
    /// Why: --driver answers the question, so it is not asked; and Enter at the question keeps
    /// Playwright, as adding always has.
    /// </summary>
    [Fact]
    public void The_flag_answers_the_question_and_enter_keeps_playwright()
    {
        var flagged = Folder("flagged");

        File.WriteAllText(Path.Combine(flagged, "Flagged.csproj"), XunitV3);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(flagged, null, null, null, yes: false, Keyboard(output, "\n"), flags: new InitFlags { Driver = "selenium" }));
        Assert.DoesNotContain("Which library drives the browser", output.ToString());
        Assert.Contains("\"Cueline.Selenium.XUnit\"", File.ReadAllText(Path.Combine(flagged, "Flagged.csproj")));

        var entered = Folder("entered");

        File.WriteAllText(Path.Combine(entered, "Entered.csproj"), XunitV3);

        Assert.Equal(0, Init.Start(entered, null, null, null, yes: false, Keyboard(new StringWriter(), string.Concat(Enumerable.Repeat("\n", 20)))));
        Assert.Contains("\"Cueline.Playwright\"", File.ReadAllText(Path.Combine(entered, "Entered.csproj")));
    }

    /// <summary>
    /// Why: a Selenium project has no Playwright Chromium to install. 'cueline install browsers' says
    /// why there is nothing to do and succeeds, running nothing; doctor says the same in its browser
    /// line, as information and never as a failure with a fix.
    /// </summary>
    [Fact]
    public async Task A_selenium_project_needs_no_browser_install()
    {
        var folder = Folder("doctor");

        Init.Run(folder, output: new StringWriter(), flags: new InitFlags { Driver = "selenium" });

        var machine = new FakeMachine(HostOs.Windows) { Variables = { ["ProgramFiles"] = Folder("program-files") } };
        var said = new StringWriter();

        Assert.Equal(0, await Browsers.InstallAsync(machine, folder, said));
        Assert.Empty(machine.Ran);
        Assert.Contains("Selenium Manager", said.ToString());

        var output = new StringWriter();

        await Doctor.RunAsync(folder, new Terminal(TextReader.Null, output, interactive: false), machine, fix: false);

        var text = output.ToString();

        Assert.Contains("browser          Selenium: Chrome not found", text);
        Assert.DoesNotContain("run: cueline install browsers", text);

        Directory.CreateDirectory(Path.Combine(machine.Variables["ProgramFiles"], "Google", "Chrome", "Application"));

        Assert.Contains(Path.Combine(machine.Variables["ProgramFiles"], "Google", "Chrome", "Application"), Doctor.SeleniumBrowser(machine));
    }

    /// <summary>
    /// Why: a project may have stories on both drivers, and the ones on Playwright still need its browser.
    /// </summary>
    [Theory]
    [InlineData("Cueline.Selenium.XUnit", null, true)]
    [InlineData("Cueline.Selenium.XUnit", "Cueline.Playwright.XUnit", false)]
    [InlineData("Cueline.Selenium", "Cueline.Playwright", false)]
    [InlineData("Cueline.Playwright.NUnit", null, false)]
    public void Only_a_project_without_playwright_needs_no_browser_install(string package, string? other, bool selenium)
    {
        var folder = Folder("both-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "Films.csproj"),
            $"<Project><PackageReference Include=\"{package}\" /><PackageReference Include=\"{other}\" /></Project>");

        Assert.Equal(selenium, Browsers.IsSelenium(folder));
    }

    /// <summary>
    /// Why: init raises a project's own older Selenium.WebDriver to the one Cueline.Selenium is built
    /// on, or the restore stops on a downgrade. The tool carries no Selenium to read that version from,
    /// so the constant has to follow the package this repository builds with.
    /// </summary>
    [Fact]
    public void The_selenium_version_init_knows_is_the_one_cueline_selenium_is_built_on()
    {
        // Selenium's assembly version stays at 4.0.0 across releases, so the package version is read
        // where this repository pins it.
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Directory.Packages.props")))
            folder = folder.Parent;

        Assert.NotNull(folder);
        Assert.Contains(
            $"<PackageVersion Include=\"Selenium.WebDriver\" Version=\"{Templates.SeleniumVersion}\" />",
            File.ReadAllText(Path.Combine(folder.FullName, "Directory.Packages.props")));
    }

    private static Terminal Quiet() => InitTerminal.Quiet(new StringWriter());

    private static Terminal Keyboard(TextWriter output, string answers) => InitTerminal.Keyboard(output, answers);

    private string Folder(string name) => root.Folder(name);

    public void Dispose() => root.Dispose();
}

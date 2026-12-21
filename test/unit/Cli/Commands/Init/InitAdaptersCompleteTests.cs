using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

public sealed class InitAdaptersCompleteTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-init-adapters-" + Guid.NewGuid().ToString("N"));

    private const string NUnit4 = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="NUnit" Version="4.3.2" />
            <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
          </ItemGroup>

        </Project>
        """;

    private const string WindowsMSTest = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0-windows</TargetFramework>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="MSTest.TestFramework" Version="4.0.0" />
            <PackageReference Include="MSTest.TestAdapter" Version="4.0.0" />
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
          </ItemGroup>

        </Project>
        """;

    /// <summary>
    /// Why: Selenium has an adapter for NUnit and for MSTest, so a new project on either gets that
    /// adapter alone, and a story with the framework's usings and the attribute its test runner needs.
    /// </summary>
    [Theory]
    [InlineData("nunit", "Cueline.Selenium.NUnit", "using NUnit.Framework;", "[TestFixture]")]
    [InlineData("mstest", "Cueline.Selenium.MSTest", "using Microsoft.VisualStudio.TestTools.UnitTesting;", "[TestClass]")]
    public void A_new_selenium_project_is_written_for_nunit_and_mstest(string framework, string package, string framework_using, string attribute)
    {
        var folder = Folder("selenium-" + framework);

        Assert.Equal(0, Init.Run(folder, framework: framework, output: new StringWriter(), flags: new InitFlags { Driver = "selenium" }));

        var project = File.ReadAllText(Directory.GetFiles(folder, "*.csproj").Single());
        var story = File.ReadAllText(Path.Combine(folder, "Stories", "HowToGetStarted.cs"));

        Assert.Contains($"\"{package}\"", project);
        Assert.DoesNotContain("Playwright", project);
        Assert.DoesNotContain("xunit", project, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"using {package};", story);
        Assert.Contains(framework_using, story);
        Assert.Contains(attribute + "\n", story.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.Contains("public sealed class HowToGetStarted : SeleniumStoryTest", story);
        Assert.DoesNotContain("Playwright", story);
    }

    /// <summary>
    /// Why: a desktop story on MSTest gets Cueline.Desktop.MSTest and [TestClass], like NUnit gets its
    /// adapter and [TestFixture]; the project is built for Windows.
    /// </summary>
    [Fact]
    public void A_new_desktop_project_is_written_for_mstest()
    {
        var folder = Folder("desktop-mstest");

        Assert.Equal(0, Init.Run(folder, framework: "mstest", target: "desktop", output: new StringWriter()));

        var project = File.ReadAllText(Directory.GetFiles(folder, "*.csproj").Single());
        var story = File.ReadAllText(Path.Combine(folder, "Stories", "HowToGetStarted.cs"));

        Assert.Contains("\"Cueline.Desktop.MSTest\"", project);
        Assert.Contains("\"MSTest.TestFramework\" Version=\"4.5.3\"", project);
        Assert.Contains("net10.0-windows", project);
        Assert.DoesNotContain("NUnit", project);
        Assert.Contains("using Cueline.Desktop.MSTest;", story);
        Assert.Contains("using Microsoft.VisualStudio.TestTools.UnitTesting;", story);
        Assert.Contains("[TestClass]", story);
        Assert.Contains(": DesktopStoryTest", story);
    }

    /// <summary>
    /// Why: all nine thread and framework pairs must be writable, and each writes its own adapter and
    /// none of the others'.
    /// </summary>
    [Theory]
    [InlineData("web", "playwright", "xunit", "Cueline.Playwright.XUnit")]
    [InlineData("web", "playwright", "nunit", "Cueline.Playwright.NUnit")]
    [InlineData("web", "playwright", "mstest", "Cueline.Playwright.MSTest")]
    [InlineData("web", "selenium", "xunit", "Cueline.Selenium.XUnit")]
    [InlineData("web", "selenium", "nunit", "Cueline.Selenium.NUnit")]
    [InlineData("web", "selenium", "mstest", "Cueline.Selenium.MSTest")]
    [InlineData("desktop", null, "xunit", "Cueline.Desktop.XUnit")]
    [InlineData("desktop", null, "nunit", "Cueline.Desktop.NUnit")]
    [InlineData("desktop", null, "mstest", "Cueline.Desktop.MSTest")]
    public void Every_thread_and_framework_pair_writes_its_adapter(string target, string? driver, string framework, string package)
    {
        var folder = Folder($"pair-{target}-{driver}-{framework}");

        Assert.Equal(0, Init.Run(folder, framework: framework, target: target, output: new StringWriter(), flags: new InitFlags { Driver = driver }));

        var project = File.ReadAllText(Directory.GetFiles(folder, "*.csproj").Single());

        Assert.Contains($"\"{package}\"", project);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(project, "Include=\"Cueline\\.[A-Za-z.]+\""));
    }

    /// <summary>
    /// Why: Cueline added to an existing NUnit project with Selenium references the NUnit adapter of
    /// Selenium, and leaves the project's own NUnit packages alone.
    /// </summary>
    [Fact]
    public void Selenium_is_added_to_an_existing_nunit_project()
    {
        var folder = Folder("existing-nunit");

        File.WriteAllText(Path.Combine(folder, "Tests.csproj"), NUnit4);

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(), flags: new InitFlags { Driver = "selenium" }));

        var project = File.ReadAllText(Path.Combine(folder, "Tests.csproj"));

        Assert.Contains("Cueline.Selenium.NUnit", project);
        Assert.DoesNotContain("Playwright", project);
        Assert.Contains("\"NUnit\"", project);
        Assert.Contains("[TestFixture]", File.ReadAllText(Directory.GetFiles(folder, "HowToGetStarted.cs", SearchOption.AllDirectories).Single()));
    }

    /// <summary>
    /// Why: a Windows MSTest project can take a desktop story: it gets Cueline.Desktop.MSTest, where
    /// it used to be refused for lack of an adapter.
    /// </summary>
    [Fact]
    public void A_desktop_story_is_added_to_an_existing_mstest_project()
    {
        var folder = Folder("existing-mstest");

        File.WriteAllText(Path.Combine(folder, "M.csproj"), WindowsMSTest);

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(), target: "desktop"));

        Assert.Contains("Cueline.Desktop.MSTest", File.ReadAllText(Path.Combine(folder, "M.csproj")));
        Assert.Contains("[TestClass]", File.ReadAllText(Directory.GetFiles(folder, "HowToGetStarted.cs", SearchOption.AllDirectories).Single()));
    }

    /// <summary>The adapter each pair is given, by the same table the existing-project path uses.</summary>
    [Theory]
    [InlineData(TestFramework.NUnit, BrowserDriver.Selenium, FilmTarget.Web, "Cueline.Selenium.NUnit")]
    [InlineData(TestFramework.MSTest, BrowserDriver.Selenium, FilmTarget.Web, "Cueline.Selenium.MSTest")]
    [InlineData(TestFramework.MSTest, BrowserDriver.Playwright, FilmTarget.Desktop, "Cueline.Desktop.MSTest")]
    public void The_adapter_follows_the_framework(TestFramework framework, BrowserDriver driver, FilmTarget target, string package)
        => Assert.Equal(package, AddingPlan.Adapter(framework, driver, target));

    private static Terminal Quiet() => new(new StringReader(string.Empty), new StringWriter(), interactive: false);

    private string Folder(string name)
    {
        var folder = Path.Combine(root, name);

        Directory.CreateDirectory(folder);

        return folder;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);

        GC.SuppressFinalize(this);
    }
}

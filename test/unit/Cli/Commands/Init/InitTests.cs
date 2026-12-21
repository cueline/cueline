using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

public sealed class InitTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// The scaffold is a whole project — the test project, cueline.json, a story, its page object and a
    /// README — so the only thing left to add is the application it films.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_a_project_that_needs_nothing_else()
    {
        var folder = Folder("my-tutorials");

        Init.Run(folder);

        Assert.All(
            [
                "MyTutorials.csproj",
                ProjectRoot.MarkerFileName,
                Path.Combine("Stories", "HowToGetStarted.cs"),
                Path.Combine("Pages", "StartPage.cs"),
                "README.md",
                ".gitignore",
            ],
            file => Assert.True(File.Exists(Path.Combine(folder, file)), file));
    }

    /// <summary>
    /// Folders are named the way folders are named, and none of those ways is a legal identifier.
    /// </summary>
    [Theory]
    [InlineData("my-tutorials", "MyTutorials")]
    [InlineData("help_videos", "HelpVideos")]
    [InlineData("Tutorials", "Tutorials")]
    [InlineData("2024 guides", "Tutorials2024Guides")]
    [InlineData("---", "Tutorials")]
    public void Turns_a_folder_name_into_something_c_sharp_will_accept(string folder, string expected)
    {
        var target = Folder(folder);

        Init.Run(target);

        Assert.True(File.Exists(Path.Combine(target, $"{expected}.csproj")), expected);
    }

    /// <summary>
    /// Somebody running this in the wrong folder should lose a minute, not their work.
    /// </summary>
    [Fact]
    public void Refuses_rather_than_overwrite_anything()
    {
        var folder = Folder("existing");

        File.WriteAllText(Path.Combine(folder, "README.md"), "mine");

        var error = Assert.Throws<RenderException>(() => Init.Run(folder));

        Assert.Contains("README.md", error.Message);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(folder, "README.md")));
        Assert.False(File.Exists(Path.Combine(folder, ProjectRoot.MarkerFileName)));
    }

    /// <summary>
    /// The scaffold has to name the version of Cueline that wrote it, or the project it makes
    /// stops matching the tool running it.
    /// </summary>
    [Fact]
    public void Asks_for_the_version_of_the_tool_that_wrote_it()
    {
        var folder = Folder("versioned");

        Init.Run(folder);

        var project = File.ReadAllText(Path.Combine(folder, "Versioned.csproj"));
        var version = PackageVersion.Current;

        Assert.Contains($"\"Cueline.Playwright.XUnit\" Version=\"{version}\"", project);
        Assert.DoesNotContain("__", project);
    }

    /// <summary>
    /// Why: xUnit is what most .NET projects test with, so a project made without saying anything is
    /// an xUnit v3 project with a story that needs no attribute. It is on VSTest (xunit.v3.mtp-off),
    /// like this repository's examples, and writes no global.json: a plain 'dotnet test' then runs it
    /// inside any repository, whatever that repository's own global.json says.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Writes_an_xunit_project_on_vstest_when_no_framework_is_named()
    {
        var folder = Folder("xunit-by-default");

        Init.Run(folder);

        var project = File.ReadAllText(Path.Combine(folder, "XunitByDefault.csproj"));
        var story = File.ReadAllText(Path.Combine(folder, "Stories", "HowToGetStarted.cs"));

        Assert.Contains("\"xunit.v3.mtp-off\"", project);
        Assert.Contains("\"xunit.runner.visualstudio\"", project);
        Assert.Contains("\"Microsoft.NET.Test.Sdk\"", project);
        Assert.DoesNotContain("NUnit", project);
        Assert.Contains("using Cueline.Playwright.XUnit;", story);
        Assert.DoesNotContain("[TestFixture]", story);
        Assert.False(File.Exists(Path.Combine(folder, "global.json")));
    }

    /// <summary>
    /// Why: NUnit and MSTest projects are still first-class — Cueline.Playwright.NUnit and Cueline.Playwright.MSTest stay
    /// shipped — and each needs its own class attribute on the story, or the framework silently never
    /// runs it. They stay on VSTest, so they get no global.json that would switch 'dotnet test' away
    /// from it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("nunit", "Cueline.Playwright.NUnit", "using NUnit.Framework;", "[TestFixture]")]
    [InlineData("NUnit", "Cueline.Playwright.NUnit", "using NUnit.Framework;", "[TestFixture]")]
    [InlineData("mstest", "Cueline.Playwright.MSTest", "using Microsoft.VisualStudio.TestTools.UnitTesting;", "[TestClass]")]
    public void Writes_the_named_framework_with_its_attribute_and_no_global_json(
        string framework, string package, string usings, string attribute)
    {
        var folder = Folder($"named-{framework}");

        Init.Run(folder, framework: framework);

        var project = File.ReadAllText(Directory.GetFiles(folder, "*.csproj").Single());
        var story = File.ReadAllText(Path.Combine(folder, "Stories", "HowToGetStarted.cs"));

        Assert.Contains($"\"{package}\"", project);
        Assert.Contains(usings, story);
        Assert.Contains($"{attribute}\npublic sealed class HowToGetStarted : PlaywrightStoryTest", story);
        Assert.DoesNotContain("__", story);
        Assert.False(File.Exists(Path.Combine(folder, "global.json")));
    }

    /// <summary>
    /// Why: a misspelt framework has to stop the command before anything is written, like a misspelt
    /// highlight — not leave half a project behind, and not quietly fall back to xUnit.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_a_framework_it_does_not_know_before_writing_anything()
    {
        var folder = Folder("unknown-framework");

        Assert.Throws<CuelineException>(() => Init.Run(folder, framework: "jest"));
        Assert.False(Directory.EnumerateFileSystemEntries(folder).Any());
    }

    /// <summary>The highlight style is chosen when the project is made, and dim when nobody chooses.</summary>
    [Theory]
    [InlineData(null, "dim")]
    [InlineData("outline", "outline")]
    [InlineData("NONE", "none")]
    public void Writes_the_chosen_highlight_into_the_configuration(string? chosen, string written)
    {
        var folder = Folder("styled");

        Init.Run(folder, chosen);

        var config = File.ReadAllText(Path.Combine(folder, ProjectRoot.MarkerFileName));

        Assert.Contains($"\"highlight\": \"{written}\"", config);
        Assert.Equal(Highlights.Parse(written), Highlights.Parse(Cueline.Artifacts.ProjectConfig.Load(folder).Look.Highlight));
    }

    /// <summary>The page travels only when it has to, unless the project chooses to centre every target.</summary>
    [Theory]
    [InlineData(null, Scroll.WhenNeeded)]
    [InlineData("center", Scroll.Center)]
    public void Writes_the_chosen_scrolling_into_the_configuration(string? chosen, Scroll expected)
    {
        var folder = Folder("scrolled");

        Init.Run(folder, scroll: chosen);

        Assert.Equal(expected, Scrolls.Parse(Cueline.Artifacts.ProjectConfig.Load(folder).Look.Scroll));
    }

    /// <summary>A style nobody knows stops before anything is written, not halfway through.</summary>
    [Fact]
    public void Refuses_a_highlight_it_does_not_know_before_writing_anything()
    {
        var folder = Folder("misspelt");

        Assert.Throws<CuelineException>(() => Init.Run(folder, "outlined"));
        Assert.False(Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any());
    }

    /// <summary>Same bytes on every machine, like everything else Cueline writes.</summary>
    [Fact]
    public void Writes_files_with_no_carriage_returns_and_no_byte_order_mark()
    {
        var folder = Folder("bytes");

        Init.Run(folder);

        var path = Path.Combine(folder, ProjectRoot.MarkerFileName);

        Assert.DoesNotContain('\r', File.ReadAllText(path));
        Assert.NotEqual<byte[]>([0xEF, 0xBB, 0xBF], File.ReadAllBytes(path).Take(3).ToArray());
    }

    /// <summary>
    /// Why: the layout puts everything of Cueline's in one folder, .cueline, beside
    /// cueline.json — scripts and assets committed, the cache never — so a new project must start
    /// with that folder and its .gitignore, and with no clutter elsewhere. The template also must not
    /// carry settings Cueline does not read ("tempo" was one), or people tune numbers that do nothing.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Starts_the_project_with_one_cueline_folder_and_no_dead_settings()
    {
        var folder = Folder("laid-out");

        Init.Run(folder);

        var ignore = Path.Combine(folder, ".cueline", ".gitignore");
        var config = File.ReadAllText(Path.Combine(folder, ProjectRoot.MarkerFileName));

        Assert.True(File.Exists(ignore));
        Assert.Contains("cache/", File.ReadAllLines(ignore));
        Assert.True(Directory.Exists(Path.Combine(folder, ".cueline", "scripts")));
        Assert.True(Directory.Exists(Path.Combine(folder, ".cueline", "assets")));
        Assert.False(Directory.Exists(Path.Combine(folder, ".cueline", "cache")));
        Assert.DoesNotContain("\"tempo\"", config);
        Assert.Contains("\"retentionDays\": 90", config);
        Assert.Equal(90, Cueline.Artifacts.ProjectConfig.Load(folder).Cache.RetentionDays);
    }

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
    }
}

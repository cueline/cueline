using System.Text;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

public sealed class InitExistingTests : IDisposable
{
    /// <summary>
    /// What 'dotnet new xunit' writes with the .NET 10 SDK, byte for byte — and Visual Studio's "xUnit
    /// Test Project" too, which hands the same template to the same template engine: a byte order
    /// mark, CRLF line endings, no line break after the last line, and xUnit v2.
    /// </summary>
    internal const string DotnetNewXunit =
        "﻿<Project Sdk=\"Microsoft.NET.Sdk\">\r\n" +
        "\r\n" +
        "  <PropertyGroup>\r\n" +
        "    <TargetFramework>net10.0</TargetFramework>\r\n" +
        "    <ImplicitUsings>enable</ImplicitUsings>\r\n" +
        "    <Nullable>enable</Nullable>\r\n" +
        "    <IsPackable>false</IsPackable>\r\n" +
        "  </PropertyGroup>\r\n" +
        "\r\n" +
        "  <ItemGroup>\r\n" +
        "    <PackageReference Include=\"coverlet.collector\" Version=\"6.0.4\" />\r\n" +
        "    <PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"17.14.1\" />\r\n" +
        "    <PackageReference Include=\"xunit\" Version=\"2.9.3\" />\r\n" +
        "    <PackageReference Include=\"xunit.runner.visualstudio\" Version=\"3.1.4\" />\r\n" +
        "  </ItemGroup>\r\n" +
        "\r\n" +
        "  <ItemGroup>\r\n" +
        "    <Using Include=\"Xunit\" />\r\n" +
        "  </ItemGroup>\r\n" +
        "\r\n" +
        "</Project>";

    /// <summary>What 'dotnet new nunit' writes with the .NET 10 SDK, line endings aside.</summary>
    private const string DotnetNewNUnit = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <LangVersion>latest</LangVersion>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <IsPackable>false</IsPackable>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="coverlet.collector" Version="6.0.4" />
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.0" />
            <PackageReference Include="NUnit" Version="4.3.2" />
            <PackageReference Include="NUnit.Analyzers" Version="4.7.0" />
            <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
          </ItemGroup>

          <ItemGroup>
            <Using Include="NUnit.Framework" />
          </ItemGroup>

        </Project>
        """;

    /// <summary>What 'dotnet new mstest' writes with the .NET 10 SDK, line endings aside.</summary>
    private const string DotnetNewMSTest = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <LangVersion>latest</LangVersion>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>

          <ItemGroup>
            <PackageReference Include="MSTest" Version="4.0.1" />
          </ItemGroup>

          <ItemGroup>
            <Using Include="Microsoft.VisualStudio.TestTools.UnitTesting" />
          </ItemGroup>

        </Project>
        """;

    /// <summary>An xUnit v3 project, the shape cueline init itself writes.</summary>
    private const string XunitV3 = """
        <Project Sdk="Microsoft.NET.Sdk">

          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
          </PropertyGroup>

          <!-- Our own tests. -->
          <ItemGroup>
            <PackageReference Include="xunit.v3.mtp-off" Version="3.2.0" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.0.0" />
          </ItemGroup>

        </Project>

        """;

    private readonly TempFolder root = new();

    /// <summary>
    /// Why: the tutorial starts with the test project Visual Studio's xUnit template makes, and
    /// 'cueline init' run in it has to add Cueline to that project — not write a second one beside it.
    /// The template gives xUnit v2, which Cueline.Playwright.XUnit cannot run on, so init switches the one package
    /// reference to xUnit v3 and adds Cueline; every other byte of the project file — the byte order
    /// mark, CRLF, the missing last line break, the order — stays as it was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Adds_cueline_to_the_project_the_xunit_template_makes_changing_only_three_lines()
    {
        var folder = Folder("Shop.Tests");
        var csproj = Path.Combine(folder, "Shop.Tests.csproj");

        File.WriteAllText(csproj, DotnetNewXunit, new UTF8Encoding(false));

        var output = new StringWriter();
        var exit = Init.Start(folder, null, null, null, yes: true, Quiet(output));

        var version = PackageVersion.Current;
        var expected = DotnetNewXunit
            .Replace("\"xunit\" Version=\"2.9.3\"", $"\"{Templates.XUnitV3Package}\" Version=\"{Templates.XUnitV3Version}\"", StringComparison.Ordinal)
            .Replace(
                "\"xunit.runner.visualstudio\" Version=\"3.1.4\" />\r\n",
                "\"xunit.runner.visualstudio\" Version=\"3.1.4\" />\r\n" +
                $"    <PackageReference Include=\"Cueline.Playwright\" Version=\"{version}\" />\r\n" +
                $"    <PackageReference Include=\"Cueline.Playwright.XUnit\" Version=\"{version}\" />\r\n",
                StringComparison.Ordinal);

        Assert.Equal(0, exit);
        Assert.Equal(new UTF8Encoding(false).GetBytes(expected), File.ReadAllBytes(csproj));
        Assert.Contains("Shop.Tests.csproj is an existing xUnit v2 (xunit 2.9.3) test project", output.ToString());
        Assert.Contains("~ xunit 2.9.3 -> xunit.v3.mtp-off 4.0.4", output.ToString());
        Assert.False(File.Exists(Path.Combine(folder, "README.md")));
        Assert.Single(Directory.GetFiles(folder, "*.csproj"));

        var config = File.ReadAllText(Path.Combine(folder, ProjectRoot.MarkerFileName));
        var story = File.ReadAllText(Path.Combine(folder, "Films", "HowToGetStarted.cs"));
        var page = File.ReadAllText(Path.Combine(folder, "Films", "StartPage.cs"));

        Assert.Contains($"\"$schema\": \"{ConfigSchema.Url}\"", config);
        Assert.Equal(["en"], ProjectConfig.Load(folder).Languages);
        Assert.Contains("cache/", File.ReadAllText(Path.Combine(folder, ".cueline", ".gitignore")));
        Assert.True(File.Exists(Path.Combine(folder, ".cueline", "scripts", ".gitkeep")));
        Assert.True(File.Exists(Path.Combine(folder, ".cueline", "assets", ".gitkeep")));
        Assert.Contains("namespace Shop.Tests.Films;", story);
        Assert.Contains("using Cueline.Playwright.XUnit;", story);
        Assert.DoesNotContain("using Shop.Tests", story);
        Assert.Contains("namespace Shop.Tests.Films;", page);
        Assert.DoesNotContain("__", story + page);
    }

    /// <summary>
    /// Why: a project already on xUnit v3 needs nothing switched — only Cueline added, beside its own
    /// references and under its own comment, indented like them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Adds_to_an_xunit_v3_project_without_switching_anything()
    {
        var folder = Folder("v3");
        var csproj = Path.Combine(folder, "Tutorials.Tests.csproj");

        File.WriteAllText(csproj, XunitV3);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(output)));

        var text = File.ReadAllText(csproj).ReplaceLineEndings("\n");

        Assert.DoesNotContain("Switching", output.ToString());
        Assert.Contains("<PackageReference Include=\"xunit.v3.mtp-off\" Version=\"3.2.0\" />", text);
        Assert.Contains("<!-- Our own tests. -->", text);
        Assert.Contains("    <PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"18.0.0\" />\n    <PackageReference Include=\"Cueline.Playwright\"", text);
        Assert.Contains("\"Cueline.Playwright.XUnit\"", text);
        Assert.EndsWith("</Project>\n", text);
        Assert.Contains("namespace Tutorials.Tests.Films;", File.ReadAllText(Path.Combine(folder, "Films", "HowToGetStarted.cs")));
    }

    /// <summary>
    /// Why: NUnit and MSTest projects get their own adapter, and the story the class attribute without
    /// which those frameworks silently never run it. The templates' versions (NUnit 4.3, MSTest 4.0)
    /// already work with Cueline, so nothing of theirs is changed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [InlineData("nunit", DotnetNewNUnit, "Cueline.Playwright.NUnit", "[TestFixture]")]
    [InlineData("mstest", DotnetNewMSTest, "Cueline.Playwright.MSTest", "[TestClass]")]
    public void Adds_the_adapter_of_an_nunit_or_mstest_project(string name, string csproj, string adapter, string attribute)
    {
        var folder = Folder($"{name}-tests");

        File.WriteAllText(Path.Combine(folder, $"{name}-tests.csproj"), csproj);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(output)));

        var text = File.ReadAllText(Path.Combine(folder, $"{name}-tests.csproj"));
        var story = File.ReadAllText(Path.Combine(folder, "Films", "HowToGetStarted.cs"));

        Assert.Contains($"<PackageReference Include=\"{adapter}\"", text);
        Assert.DoesNotContain("~ ", output.ToString());
        Assert.Equal(csproj.Split('\n').Length + 2, text.Split('\n').Length);
        Assert.Contains($"{attribute}\npublic sealed class HowToGetStarted : PlaywrightStoryTest", story);
        Assert.Contains($"namespace {name}_tests.Films;", story);
    }

    /// <summary>
    /// Why: somebody running init twice, or in a project that already has a cueline.json or a story of
    /// that name, must not lose a line of their own. A file that is there is kept and said to be; the
    /// example is left out whole rather than half written, since a story beside somebody else's page
    /// object would not build.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Never_overwrites_a_file_that_is_already_there()
    {
        var folder = Folder("kept");

        File.WriteAllText(Path.Combine(folder, "Kept.csproj"), XunitV3);
        File.WriteAllText(Path.Combine(folder, ProjectRoot.MarkerFileName), "{ \"languages\": [\"pl\"] }");
        Directory.CreateDirectory(Path.Combine(folder, "Films"));
        File.WriteAllText(Path.Combine(folder, "Films", "HowToGetStarted.cs"), "// mine");

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(output)));

        Assert.Equal("{ \"languages\": [\"pl\"] }", File.ReadAllText(Path.Combine(folder, ProjectRoot.MarkerFileName)));
        Assert.Equal("// mine", File.ReadAllText(Path.Combine(folder, "Films", "HowToGetStarted.cs")));
        Assert.False(File.Exists(Path.Combine(folder, "Films", "StartPage.cs")));
        Assert.Contains("= cueline.json", output.ToString());
        Assert.Contains("the example is left out", output.ToString());
        Assert.Contains("\"Cueline.Playwright.XUnit\"", File.ReadAllText(Path.Combine(folder, "Kept.csproj")));
    }

    /// <summary>
    /// Why: a project that cannot take Cueline as it stands — two test projects and no say which, a
    /// framework older than .NET 10, or "no" to switching xUnit v2 — has to be told so in a sentence
    /// before anything is changed, never left half changed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_what_it_cannot_add_to_and_changes_nothing()
    {
        var two = Folder("two");

        File.WriteAllText(Path.Combine(two, "A.Tests.csproj"), XunitV3);
        File.WriteAllText(Path.Combine(two, "B.Tests.csproj"), DotnetNewNUnit);

        var error = Assert.Throws<CuelineException>(() => Init.Start(two, null, null, null, yes: true, Quiet(new StringWriter())));

        Assert.Contains("--project", error.Message);
        Assert.Equal(2, Directory.EnumerateFileSystemEntries(two).Count());

        var old = Folder("old");

        File.WriteAllText(Path.Combine(old, "Old.csproj"), XunitV3.Replace("net10.0", "net8.0", StringComparison.Ordinal));

        Assert.Contains("net8.0", Assert.Throws<CuelineException>(() => Init.Start(old, null, null, null, yes: true, Quiet(new StringWriter()))).Message);
        Assert.Single(Directory.EnumerateFileSystemEntries(old));

        var declined = Folder("declined");
        var csproj = Path.Combine(declined, "Declined.csproj");

        File.WriteAllText(csproj, DotnetNewXunit);

        var output = new StringWriter();
        var exit = Init.Start(declined, null, null, null, yes: false, Quiet(output), flags: new InitFlags { Switch = false });

        Assert.Equal(1, exit);
        Assert.Equal(Unchanged, File.ReadAllBytes(csproj));
        Assert.Single(Directory.EnumerateFileSystemEntries(declined));
        Assert.Contains("Nothing was changed", output.ToString());
    }

    /// <summary>
    /// Why: --dry-run is how a person — or the script of a tutorial film — sees exactly what init would
    /// change before it does: every package line, every file. It changes nothing at all.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_dry_run_shows_every_change_and_makes_none()
    {
        var folder = Folder("dry");
        var csproj = Path.Combine(folder, "Dry.csproj");

        File.WriteAllText(csproj, DotnetNewXunit);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: false, Quiet(output), flags: new InitFlags { DryRun = true }));

        var said = output.ToString();

        Assert.Equal(Unchanged, File.ReadAllBytes(csproj));
        Assert.Single(Directory.EnumerateFileSystemEntries(folder));
        Assert.Contains("~ xunit 2.9.3 -> xunit.v3.mtp-off 4.0.4", said);
        Assert.Contains("+ Cueline.Playwright.XUnit ", said);
        Assert.Contains("+ cueline.json", said);
        Assert.Contains("+ Films/HowToGetStarted.cs", said);
        Assert.Contains("Dry run: nothing was changed.", said);
    }

    /// <summary>
    /// Why: at a keyboard, adding asks only what the project does not already say — no name, no "what
    /// will you film", no framework — and the switch from xUnit v2 first, with exactly what changes,
    /// so "no" is said before the other questions. Enter all the way down switches and adds.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void At_a_keyboard_it_asks_about_the_switch_first_and_then_only_about_the_films()
    {
        var no = Folder("no");

        File.WriteAllText(Path.Combine(no, "No.csproj"), DotnetNewXunit);

        var refused = new StringWriter();

        Assert.Equal(1, Init.Start(no, null, null, null, yes: false, Keyboard(refused, "n\n")));
        Assert.DoesNotContain("Languages", refused.ToString());
        Assert.Equal(Unchanged, File.ReadAllBytes(Path.Combine(no, "No.csproj")));

        var yes = Folder("yes");

        File.WriteAllText(Path.Combine(yes, "Yes.csproj"), DotnetNewXunit);

        var output = new StringWriter();
        var exit = Init.Start(yes, null, null, null, yes: false, Keyboard(output, string.Concat(Enumerable.Repeat("\n", 20))));
        var said = output.ToString();

        Assert.Equal(0, exit);
        Assert.Contains("Switch the project to xUnit v3?", said);
        Assert.True(said.IndexOf("Switch the project", StringComparison.Ordinal) < said.IndexOf("Languages", StringComparison.Ordinal));
        Assert.Contains("Add an example story", said);
        Assert.Contains("Make these changes?", said);
        Assert.DoesNotContain("Project name", said);
        Assert.DoesNotContain("What will you film?", said);
        Assert.DoesNotContain("Which test framework", said);
        Assert.Contains("\"xunit.v3.mtp-off\"", File.ReadAllText(Path.Combine(yes, "Yes.csproj")));
        Assert.True(File.Exists(Path.Combine(yes, "Films", "HowToGetStarted.cs")));
    }

    /// <summary>
    /// Why: every question has a flag, so CI and the script a tutorial film is made from get exactly
    /// what a person at the keyboard would. Each one has to land in cueline.json in the shape the rest
    /// of Cueline reads.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_question_has_a_flag()
    {
        var folder = Folder("flags");

        File.WriteAllText(Path.Combine(folder, "Flags.csproj"), XunitV3);

        var flags = new InitFlags
        {
            Engine = "azure",
            Voices = ["pl=pl-PL-MarekNeural", "en=piper:en_US-amy-medium"],
            Click = "none",
            Size = "1920x1080",
            Films = "films",
            Retention = "7",
            Example = false,
        };

        Assert.Equal(0, Init.Start(folder, "outline", "center", null, yes: false, Quiet(new StringWriter()), languages: "en,pl", flags: flags));

        var config = ProjectConfig.Load(folder);

        Assert.Equal(["en", "pl"], config.Languages);
        Assert.Equal(new VoiceEntry("piper", "en_US-amy-medium"), config.Voices["en"]);
        Assert.Equal(new VoiceEntry("azure", "pl-PL-MarekNeural"), config.Voices["pl"]);
        Assert.Equal("outline", config.Look.Highlight);
        Assert.Equal("center", config.Look.Scroll);
        Assert.Equal("none", config.Look.Click?.Mark);
        Assert.Equal((1920, 1080), (config.Capture.Width, config.Capture.Height));
        Assert.Equal("films", config.Paths.Films);
        Assert.Equal(7, config.Cache.RetentionDays);
        Assert.False(Directory.Exists(Path.Combine(folder, "Films")));
    }

    /// <summary>
    /// Why: the versions init switches a project to are the versions the new-project templates use, so
    /// a project init added Cueline to and one it made from scratch are on the same packages — one
    /// place to raise them, not two that drift apart.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Switches_to_the_versions_the_new_project_templates_use()
    {
        Assert.Contains($"\"{Templates.XUnitV3Package}\" Version=\"{Templates.XUnitV3Version}\"", Templates.Project(TestFramework.XUnit));
        Assert.Contains($"\"xunit.runner.visualstudio\" Version=\"{Templates.XUnitRunnerVersion}\"", Templates.Project(TestFramework.XUnit));
        Assert.Contains($"\"NUnit\" Version=\"{Templates.NUnitVersion}\"", Templates.Project(TestFramework.NUnit));
        Assert.Contains($"\"NUnit3TestAdapter\" Version=\"{Templates.NUnitAdapterVersion}\"", Templates.Project(TestFramework.NUnit));
        Assert.Contains($"\"MSTest.TestFramework\" Version=\"{Templates.MSTestVersion}\"", Templates.Project(TestFramework.MSTest));
    }

    /// <summary>
    /// Why: at a keyboard, a flag that answers one question (the languages, say) is not a yes to
    /// rewriting the project file: the switch from xUnit v2 and the changes as a whole are still asked.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_flag_at_a_keyboard_is_not_a_yes_to_changing_the_project()
    {
        var folder = Folder("flag-keyboard");

        File.WriteAllText(Path.Combine(folder, "Flagged.csproj"), DotnetNewXunit);

        var output = new StringWriter();

        Assert.Equal(1, Init.Start(folder, null, null, null, yes: false, Keyboard(output, "n\n"), languages: "pl"));
        Assert.Contains("Switch the project to xUnit v3?", output.ToString());
        Assert.Equal(Unchanged, File.ReadAllBytes(Path.Combine(folder, "Flagged.csproj")));
        Assert.Single(Directory.EnumerateFileSystemEntries(folder));
    }

    /// <summary>
    /// Why: a reference added inside an ItemGroup with a Condition would be there for one build and
    /// missing from the next. Cueline goes beside the references every build sees.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Never_adds_a_reference_inside_a_conditional_group()
    {
        var folder = Folder("conditional");
        var csproj = Path.Combine(folder, "Conditional.csproj");

        File.WriteAllText(csproj, """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup Condition="'$(Configuration)' == 'Debug'">
                <PackageReference Include="coverlet.collector" Version="6.0.4" />
              </ItemGroup>
              <ItemGroup>
                <PackageReference Include="xunit.v3.mtp-off" Version="4.0.2" />
              </ItemGroup>
            </Project>
            """);

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(new StringWriter()), flags: new InitFlags { Example = false }));

        var text = File.ReadAllText(csproj).ReplaceLineEndings("\n");
        var conditional = text[..text.IndexOf("</ItemGroup>", StringComparison.Ordinal)];

        Assert.DoesNotContain("Cueline", conditional);
        Assert.Contains("<PackageReference Include=\"xunit.v3.mtp-off\" Version=\"4.0.2\" />\n    <PackageReference Include=\"Cueline.Playwright\"", text);
    }

    /// <summary>
    /// Why: two cases init cannot settle alone must stop with nothing changed — versions kept
    /// centrally (a Directory.Packages.props above the project: a Version attribute added there breaks
    /// the restore), and an xUnit v2 project with another package built for v2 (Verify.Xunit, say),
    /// which switching xunit alone would leave not building.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Refuses_central_versions_and_packages_built_for_xunit_v2()
    {
        var central = Folder("central");
        var inner = Path.Combine(central, "tests");

        Directory.CreateDirectory(inner);
        File.WriteAllText(Path.Combine(central, "Directory.Packages.props"), "<Project />");
        File.WriteAllText(Path.Combine(inner, "Central.csproj"), XunitV3);

        Assert.Contains("Directory.Packages.props", Assert.Throws<CuelineException>(() => Init.Start(inner, null, null, null, yes: true, Quiet(new StringWriter()))).Message);
        Assert.Single(Directory.EnumerateFileSystemEntries(inner));

        var verify = Folder("verify");
        var csproj = Path.Combine(verify, "Verify.csproj");
        var text = DotnetNewXunit.Replace(
            "    <PackageReference Include=\"xunit\" Version=\"2.9.3\" />\r\n",
            "    <PackageReference Include=\"xunit\" Version=\"2.9.3\" />\r\n    <PackageReference Include=\"Verify.Xunit\" Version=\"28.0.0\" />\r\n",
            StringComparison.Ordinal);

        File.WriteAllText(csproj, text);

        Assert.Contains("Verify.Xunit", Assert.Throws<CuelineException>(() => Init.Start(verify, null, null, null, yes: true, Quiet(new StringWriter()))).Message);
        Assert.Equal(new UTF8Encoding(false).GetBytes(text), File.ReadAllBytes(csproj));
    }

    /// <summary>The template's project file as bytes: reading it as text would drop its byte order mark.</summary>
    private static byte[] Unchanged => new UTF8Encoding(false).GetBytes(DotnetNewXunit);

    private static Terminal Quiet(TextWriter output) => InitTerminal.Quiet(output);

    private static Terminal Keyboard(TextWriter output, string answers) => InitTerminal.Keyboard(output, answers);

    private string Folder(string name) => root.Folder(name);

    public void Dispose() => root.Dispose();
}

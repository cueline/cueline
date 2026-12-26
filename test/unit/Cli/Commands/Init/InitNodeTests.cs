using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

public sealed class InitNodeTests : IDisposable
{
    /// <summary>What 'npm init -y' and then 'npm i -D @playwright/test' leave in package.json.</summary>
    private const string NpmWithPlaywright = """
        {
          "name": "shop-e2e",
          "version": "1.0.0",
          "main": "index.js",
          "scripts": {
            "test": "echo \"Error: no test specified\" && exit 1"
          },
          "license": "ISC",
          "devDependencies": {
            "@playwright/test": "^1.65.0"
          }
        }
        """;

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: the TypeScript tutorial starts from an empty npm project with Playwright Test, and
    /// 'cueline init' there must add Cueline beside its tests — cueline.json that plays the stories
    /// through "npx playwright test", .cueline/ and a TypeScript example — not write a .NET project,
    /// and not touch package.json, which npm owns.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Adds_cueline_to_a_playwright_test_project_without_a_dotnet_project()
    {
        var folder = Folder("shop-e2e");

        File.WriteAllText(Path.Combine(folder, "package.json"), NpmWithPlaywright);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(output)));

        var text = output.ToString();
        var config = ProjectConfig.Load(folder);
        var story = File.ReadAllText(Path.Combine(folder, "tests", "how-to-get-started.spec.ts"));

        Assert.Empty(Directory.GetFiles(folder, "*.csproj", SearchOption.AllDirectories));
        Assert.Equal(NpmWithPlaywright, File.ReadAllText(Path.Combine(folder, "package.json")));
        Assert.Equal("npx playwright test", config.Test.Command);
        Assert.Equal(["en"], config.Languages);
        Assert.Contains($"\"$schema\": \"{ConfigSchema.Url}\"", File.ReadAllText(Path.Combine(folder, ProjectRoot.MarkerFileName)));
        Assert.Empty(Doctor.UnknownSettings(File.ReadAllText(Path.Combine(folder, ProjectRoot.MarkerFileName))));
        Assert.True(File.Exists(Path.Combine(folder, ".cueline", "scripts", ".gitkeep")));
        Assert.Contains("cache/", File.ReadAllText(Path.Combine(folder, ".cueline", ".gitignore")));
        Assert.Contains("from '@cueline/e2e/playwright'", story);
        Assert.Contains("story(test, 'HowToGetStarted', {}, stage => [", story);
        Assert.Null(config.Url);
        Assert.Contains(".chapter('en', 'How to get started')", story);
        Assert.Contains("package.json is a Playwright Test project", text);
        Assert.Contains("npm install --save-dev @cueline/e2e", text);
        Assert.Contains("npx playwright install chromium", text);
        Assert.Contains("cueline render how-to-get-started", text);
        Assert.DoesNotContain("dotnet build", text);
    }

    /// <summary>
    /// Why: 'npm init playwright' writes a playwright.config.ts whose testDir is ./tests, and a project
    /// of somebody's own may keep its stories elsewhere under another testMatch. The example goes where
    /// that config looks, named the way it matches — and every language gets its sentences, with
    /// /* translate */ where there is no translation yet.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Puts_the_example_where_playwright_config_looks_and_says_it_in_every_language()
    {
        var folder = Folder("stories-project");

        File.WriteAllText(Path.Combine(folder, "package.json"), NpmWithPlaywright);
        File.WriteAllText(Path.Combine(folder, "playwright.config.ts"), """
            import { defineConfig } from '@playwright/test';

            export default defineConfig({
              testDir: './e2e/films',
              testMatch: '*.story.ts',
            });
            """);

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(new StringWriter()), languages: "en,pl,it"));

        var story = File.ReadAllText(Path.Combine(folder, "e2e", "films", "how-to-get-started.story.ts"));

        Assert.Contains(".cue('pl', 'To jest strona, o której jest ta historia.')", story);
        Assert.Contains(".cue('it', /* translate */ 'This is the page the story is about.')", story);
        Assert.Contains(".cue('fr', 'Chaque étape ne fait qu\\'une chose, avec une phrase pour la dire.')", Templates.TypeScriptStoryFor(new InitOptions
        {
            Languages = ["fr"],
            Voices = new Dictionary<string, VoiceEntry>(StringComparer.Ordinal) { ["fr"] = new("piper", "fr") },
        }));
    }

    /// <summary>
    /// Why: a start on the project's own application leaves the address to "url" in cueline.json, as
    /// the .NET scaffold does, and a file already there — cueline.json above all — is kept as it is.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Starts_on_the_projects_own_page_and_keeps_what_is_already_there()
    {
        var folder = Folder("own");

        File.WriteAllText(Path.Combine(folder, "package.json"), NpmWithPlaywright.Replace(
            "\"@playwright/test\": \"^1.65.0\"", "\"@playwright/test\": \"^1.65.0\",\n    \"@cueline/e2e\": \"^1.0.0\"", StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(folder, ".cueline"));
        File.WriteAllText(Path.Combine(folder, ".cueline", ".gitignore"), "mine\n");

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Quiet(output), start: "http://localhost:4200"));

        var story = File.ReadAllText(Path.Combine(folder, "tests", "how-to-get-started.spec.ts"));

        Assert.Equal("http://localhost:4200", ProjectConfig.Load(folder).Url);
        Assert.Contains("story(test, 'HowToGetStarted', {}, stage => [", story);
        Assert.DoesNotContain("url:", story, StringComparison.Ordinal);
        Assert.Equal("mine\n", File.ReadAllText(Path.Combine(folder, ".cueline", ".gitignore")));
        Assert.Contains("= .cueline/.gitignore", output.ToString());
        Assert.DoesNotContain("npm install --save-dev", output.ToString());
    }

    /// <summary>
    /// Why: --framework names a .NET test framework; a Playwright Test project has none, and a package.json
    /// without Playwright Test is not one to add stories to, so the folder gets the .NET project it always did.
    /// </summary>
    [Fact]
    public void Refuses_a_dotnet_framework_and_leaves_other_npm_folders_as_before()
    {
        var playwright = Folder("playwright");
        var plain = Folder("plain");

        File.WriteAllText(Path.Combine(playwright, "package.json"), NpmWithPlaywright);
        File.WriteAllText(Path.Combine(plain, "package.json"), """{ "name": "plain", "version": "1.0.0" }""");

        Assert.Contains("--framework", Assert.Throws<CuelineException>(() => Init.Start(playwright, null, null, "nunit", yes: true, Quiet(new StringWriter()))).Message);
        Assert.Equal(0, Init.Start(plain, null, null, null, yes: true, Quiet(new StringWriter())));
        Assert.True(File.Exists(Path.Combine(plain, "Plain.csproj")));
    }

    /// <summary>
    /// Why: --dry-run says what would be added and writes nothing, as it does for a .NET project.
    /// </summary>
    [Fact]
    public void A_dry_run_writes_nothing()
    {
        var folder = Folder("dry");

        File.WriteAllText(Path.Combine(folder, "package.json"), NpmWithPlaywright);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: false, Quiet(output), flags: new InitFlags { DryRun = true }));
        Assert.Contains("+ cueline.json", output.ToString());
        Assert.Contains("+ tests/how-to-get-started.spec.ts", output.ToString());
        Assert.Contains("Dry run: nothing was changed.", output.ToString());
        Assert.False(File.Exists(Path.Combine(folder, ProjectRoot.MarkerFileName)));
    }

    /// <summary>
    /// Why: a TypeScript project gets cueline from npm, and npx is how it is run there; the "Next" that
    /// init prints after npx names "npx --no-install cueline doctor" and "npx --no-install cueline render", which work, and not
    /// "cueline doctor", which is not on the PATH.
    /// </summary>
    [Fact]
    public void Started_by_npx_the_next_steps_say_npx_cueline()
    {
        var folder = Folder("npx");

        File.WriteAllText(Path.Combine(folder, "package.json"), NpmWithPlaywright);

        var output = new StringWriter();

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: true, Launcher.For(Quiet(output), Launcher.Npx)));

        var text = output.ToString();

        Assert.Contains("  npx --no-install cueline doctor ", text);
        Assert.Contains("  npx --no-install cueline render how-to-get-started", text);
        Assert.Contains("npx playwright install chromium", text);
        Assert.DoesNotContain("npx npx", text);
        Assert.DoesNotContain("  cueline doctor", text);
    }

    /// <summary>
    /// Why: an npm project is on Playwright Test, so there is no library to choose; asked anyway, an
    /// answer of "selenium" would be taken and do nothing.
    /// </summary>
    [Fact]
    public void At_a_keyboard_an_npm_project_is_not_asked_which_library_drives_the_browser()
    {
        var folder = Folder("asked");

        File.WriteAllText(Path.Combine(folder, "package.json"), NpmWithPlaywright);

        var output = new StringWriter();
        var enter = new StringReader(string.Concat(Enumerable.Repeat("\n", 30)));

        Assert.Equal(0, Init.Start(folder, null, null, null, yes: false, new Terminal(enter, output, interactive: true)));

        Assert.Contains("Languages", output.ToString());
        Assert.DoesNotContain(Drivers.Question, output.ToString());
    }

    private static Terminal Quiet(TextWriter output) => new(new StringReader(string.Empty), output, interactive: false);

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

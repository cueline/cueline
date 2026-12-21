using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Cli.Installers;
using Cueline.Cli.Mcp;

using ModelContextProtocol;

namespace Cueline.Tests;

/// <summary>
/// cueline mcp, lexicon check, whats-new and install browsers in a TypeScript project — npm, Playwright
/// Test and @cueline/e2e, with "test.command" in cueline.json — without Node.js: the project's files and
/// the steps.json its tests would write. Playing the tests for real is checked by hand.
/// </summary>
public sealed class TypeScriptToolsTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-ts-" + Guid.NewGuid().ToString("N"));

    public TypeScriptToolsTests()
    {
        Directory.CreateDirectory(Path.Combine(root, "tests", "pages"));
        File.WriteAllText(Path.Combine(root, "package.json"), """{ "name": "shop", "devDependencies": { "@playwright/test": "^1.65.0", "@cueline/e2e": "^1.0.0" } }""");
        File.WriteAllText(Path.Combine(root, ProjectConfig.FileName), """
            { "languages": ["en", "pl"], "test": { "command": "npx playwright test" }, "paths": { "films": "films" } }
            """);
        File.WriteAllText(Path.Combine(root, "tests", "adding-a-customer.spec.ts"), """
            import { test } from '@playwright/test';
            import { story, Step } from '@cueline/e2e/playwright';
            import { CustomersPage } from './pages/customers-page';

            story(test, 'HowToAddACustomer', { url: '/' }, stage => {
              const customers = new CustomersPage(stage);
              return [Step.do(() => customers.open()).cue('en', 'Open the list.').cue('pl', 'Otwórz listę.')];
            });
            """);
        File.WriteAllText(Path.Combine(root, "tests", "history.spec.ts"), """
            story(test, 'Reading the history', {}, () => []);
            story(test, 'Anything', { slug: 'exporting-csv' }, () => []);
            """);
        File.WriteAllText(Path.Combine(root, "tests", "pages", "customers-page.ts"), """
            import type { Stage } from '@cueline/e2e/playwright';

            export class CustomersPage {
              constructor(private readonly stage: Stage) {}
              async open(): Promise<void> {}
            }

            export class Helpers {}
            """);
        File.WriteAllText(Path.Combine(root, "tests", "search.ts"), """
            export class SearchBox extends PageObject {}
            class Formatting {}
            """);
        File.WriteAllText(Path.Combine(root, "tests", "types.d.ts"), "declare class Declared { constructor(stage: Stage) }");
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: an agent in a TypeScript project finds a story's source the way @cueline/e2e names it — the
    /// story's name made into a slug, or the slug its options give — and the page objects in the styles
    /// TypeScript has: a class handed the Stage, one that extends a PageObject, one in a pages folder.
    /// </summary>
    [Fact]
    public void Finds_a_storys_source_and_the_page_objects_in_typescript()
    {
        var project = McpProject.Open(root, assembly: null);

        Assert.True(project.IsContract);
        Assert.Equal([Path.Combine(root, "tests", "adding-a-customer.spec.ts")], project.DeclaringStory("how-to-add-a-customer"));
        Assert.Equal([Path.Combine(root, "tests", "history.spec.ts")], project.DeclaringStory("reading-the-history"));
        Assert.Equal([Path.Combine(root, "tests", "history.spec.ts")], project.DeclaringStory("exporting-csv"));
        Assert.Empty(project.DeclaringStory("anything-else"));

        var pages = project.PageObjects().Select(p => (p.Name, p.Style)).Order().ToList();

        Assert.Equal([("CustomersPage", "composition"), ("Helpers", "page"), ("SearchBox", "inheritance")], pages);
        Assert.Equal("reading-the-history", McpProject.ScriptSlug("Reading the history"));
        Assert.Equal("how-to-add-a-customer", McpProject.ScriptSlug("HowToAddACustomerStory"));
    }

    /// <summary>
    /// Why: a project played through "test.command" has no assembly, so naming one is refused with the
    /// reason, and the agent is handed the TypeScript rules and page rather than the .NET ones.
    /// </summary>
    [Fact]
    public async Task Serves_a_typescript_project_without_an_assembly()
    {
        Assert.Throws<McpException>(() => McpProject.Open(root, Path.Combine("bin", "x.dll")));

        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));
        var cancel = TestContext.Current.CancellationToken;

        var named = await mcp.CallAsync("list_stories", new() { ["assembly"] = Path.Combine("bin", "x.dll") });

        Assert.True(named.IsError);
        Assert.Contains("no assembly to name", McpHarness.Text(named), StringComparison.Ordinal);

        var rules = await mcp.Client.ReadResourceAsync("cueline://docs/writing-stories", cancellationToken: cancel);
        var readme = await mcp.Client.ReadResourceAsync("cueline://docs/readme", cancellationToken: cancel);
        var prompt = await mcp.Client.GetPromptAsync(
            "write_story", new Dictionary<string, object?> { ["feature"] = "exporting a report" }, cancellationToken: cancel);
        var said = string.Join("\n", prompt.Messages.Select(m => m.Content).OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(t => t.Text));

        Assert.Contains("story(test, 'HowToAddACustomer'", Text(rules), StringComparison.Ordinal);
        Assert.Contains("@cueline/e2e", Text(readme), StringComparison.Ordinal);
        Assert.Contains("stage.camera.click", said, StringComparison.Ordinal);
        Assert.Contains("No AI looks for selectors during recording", said, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a step that fails in a TypeScript story leaves the .NET SDK's failure.json in CUELINE_OUT, so
    /// read_report (and render, which reads the same files) hands the agent the same structured failure,
    /// and cueline render says in its error where the story stopped. The file is the one @cueline/e2e
    /// writes: a Playwright call log, a language's own folder, a .ts source line.
    /// </summary>
    [Fact]
    public async Task Reads_the_failure_a_typescript_story_wrote()
    {
        var work = Path.Combine(root, ".cueline", "cache", "work", "how-to-add-a-customer");
        var run = Path.Combine(work, "pl");

        Directory.CreateDirectory(run);
        File.WriteAllBytes(Path.Combine(run, FailureFile.ScreenshotFileName), [137, 80, 78, 71]);
        File.WriteAllText(Path.Combine(run, FailureFile.FileName), """
            {
              "cueline": "0.1",
              "slug": "how-to-add-a-customer",
              "language": "pl",
              "run": "frames",
              "step": 2,
              "position": 3,
              "kind": "action",
              "cue": {
                "en": "Click Save.",
                "pl": "Kliknij Zapisz."
              },
              "exception": "TimeoutError",
              "message": "locator.click: Timeout 2000ms exceeded.\nCall log:\n  - waiting for getByRole('button', { name: 'Save' })\n",
              "locator": "getByRole('button', { name: 'Save' })",
              "source": [
                "C:/shop/tests/pages/customers-page.ts:12",
                "C:/shop/tests/adding-a-customer.spec.ts:7"
              ],
              "screenshot": "failure.png"
            }
            """.ReplaceLineEndings("\n"));

        var note = ContractRunner.FailureNote(work, "pl");

        Assert.Contains("Step 2 failed: TimeoutError: locator.click: Timeout 2000ms exceeded.", note, StringComparison.Ordinal);
        Assert.Contains("Waiting for: getByRole('button', { name: 'Save' }).", note, StringComparison.Ordinal);
        Assert.Contains("At: C:/shop/tests/pages/customers-page.ts:12.", note, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(run, FailureFile.ScreenshotFileName), note, StringComparison.Ordinal);
        Assert.Equal(string.Empty, ContractRunner.FailureNote(work, "en"));

        await using (var mcp = await McpHarness.StartAsync(CuelineServer.Options(root)))
        {
            var report = McpHarness.Json(await mcp.CallAsync("read_report", new() { ["slug"] = "how-to-add-a-customer" }));
            var failure = report.GetProperty("failures")[0];

            Assert.Equal("pl", failure.GetProperty("language").GetString());
            Assert.Equal(2, failure.GetProperty("step").GetInt32());
            Assert.Equal("Kliknij Zapisz.", failure.GetProperty("cue").GetProperty("pl").GetString());
            Assert.Equal("getByRole('button', { name: 'Save' })", failure.GetProperty("locator").GetString());
            Assert.Equal("C:/shop/tests/pages/customers-page.ts:12", failure.GetProperty("source")[0].GetString());
            Assert.Equal(Path.Combine(run, FailureFile.ScreenshotFileName), failure.GetProperty("screenshot").GetString());
        }

        ContractRunner.ClearFailure(work, "pl");

        Assert.False(File.Exists(Path.Combine(run, FailureFile.FileName)));
        Assert.False(File.Exists(Path.Combine(run, FailureFile.ScreenshotFileName)));
    }

    /// <summary>
    /// Why: in a TypeScript project the cues, chapters and release marks come from the steps.json the
    /// tests write on a describing run — the same document a .NET assembly gives — so lexicon check,
    /// whats-new and stories --json read one shape whichever language the stories are in.
    /// </summary>
    [Fact]
    public void Reads_cues_chapters_and_release_marks_from_what_the_tests_described()
    {
        var old = Steps("old-story", 2, since: null,
            new StepEntry(1, "still", Lines(("en", "Old", ["The API is here."]), ("pl", "Stare", ["Tu jest API."]))),
            new StepEntry(2, "action", Lines(("en", "Music", ["Play it."]), ("pl", "Muzyka", ["Zagraj."])), Since: "2.4"),
            new StepEntry(null, "offCamera", null));
        var fresh = Steps("new-story", 1, since: "2.4",
            new StepEntry(1, "still", Lines(("en", "New", ["Say hello to the PhD."]))));

        var parts = WhatsNew.Select([old, fresh], "2.4");

        Assert.Equal(["new-story", "old-story"], parts.Select(p => p.Story.Slug));
        Assert.Null(parts[0].Step);
        Assert.Equal(2, parts[1].Step!.Number);
        Assert.Equal("Muzyka", parts[1].Step!.ChapterFor("pl"));
        Assert.Empty(WhatsNew.Select([old, fresh], "2.5"));

        var cues = LexiconTool.Cues(old).Concat(LexiconTool.Cues(fresh)).ToList();

        Assert.Contains(("old-story", "pl", "Tu jest API."), cues);
        Assert.Contains(("new-story", "en", "Say hello to the PhD."), cues);
        Assert.Equal(5, cues.Count);

        var listed = Stories.Describe(old);

        Assert.Null(listed.Type);
        Assert.Equal(2, listed.Steps);
        Assert.Equal([1, 2], listed.Chapters.Select(c => c.Step));
        Assert.Equal("Muzyka", listed.Chapters[1].Titles["pl"]);
    }

    /// <summary>
    /// Why: the browser a Playwright Test project needs is the one its own Playwright, in node_modules,
    /// was made for. cueline install browsers downloads it with that Playwright's installer — what
    /// 'npx playwright install chromium' runs — and never sends anybody to 'dotnet build'.
    /// </summary>
    [Fact]
    public async Task Installs_the_browser_of_the_projects_npm_playwright()
    {
        var output = new StringWriter();
        var machine = new FakeMachine(HostOs.Windows) { Starting = { "node" }, Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = Path.Combine(root, "store") } };

        var missing = await Assert.ThrowsAsync<CuelineException>(() => Browsers.InstallAsync(machine, root, output));

        Assert.Contains("npm install", missing.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet build", missing.Message, StringComparison.Ordinal);

        var core = Path.Combine(root, "node_modules", "playwright-core");

        Directory.CreateDirectory(core);
        File.WriteAllText(Path.Combine(core, "cli.js"), string.Empty);
        File.WriteAllText(Path.Combine(core, "package.json"), """{ "name": "playwright-core", "version": "1.65.0" }""");
        File.WriteAllText(Path.Combine(core, "browsers.json"), """{ "browsers": [ { "name": "chromium", "revision": "1260" } ] }""");

        var exit = await Browsers.InstallAsync(machine, root, output);
        var (program, arguments) = machine.Ran.Single();

        Assert.Equal(0, exit);
        Assert.Equal("node", program);
        Assert.Equal([Path.Combine(core, "cli.js"), "install", "chromium"], arguments);
        Assert.Contains(NodeProject.InstallBrowser, output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet build", output.ToString(), StringComparison.Ordinal);

        var noNode = new FakeMachine(HostOs.Windows) { Variables = { ["PLAYWRIGHT_BROWSERS_PATH"] = Path.Combine(root, "store") } };

        await Assert.ThrowsAsync<CuelineException>(() => Browsers.InstallAsync(noNode, root, new StringWriter()));
        Assert.Empty(noNode.Ran);
    }

    private static StepsDocument Steps(string slug, int order, string? since, params StepEntry[] steps)
        => new(
            "1", slug, order, 0, false, ["en", "pl"],
            new Dictionary<string, string> { ["en"] = slug }, steps, Since: since);

    private static Dictionary<string, LineEntry> Lines(params (string Language, string Chapter, string[] Cues)[] lines)
        => lines.ToDictionary(l => l.Language, l => new LineEntry(l.Chapter, l.Cues), StringComparer.Ordinal);

    private static string Text(ModelContextProtocol.Protocol.ReadResourceResult result)
        => string.Join("\n", result.Contents.OfType<ModelContextProtocol.Protocol.TextResourceContents>().Select(c => c.Text));
}

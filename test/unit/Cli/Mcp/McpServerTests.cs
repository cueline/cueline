using System.Text.Json;

using Cueline.Artifacts;
using Cueline.Cli.Mcp;

using ModelContextProtocol;

namespace Cueline.Tests;

/// <summary>
/// cueline mcp without a browser: what the server offers, the fence around the project, and the shape
/// of a failed step as an agent receives it. Rendering for real is in the browser tests.
/// </summary>
public sealed class McpServerTests : IDisposable
{
    private static readonly string[] Expected =
    [
        "doctor", "lexicon_check", "list_page_objects", "list_stories", "read_guide", "read_report", "read_story",
        "render", "voices",
    ];

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-mcp-" + Guid.NewGuid().ToString("N"));

    public McpServerTests()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "cueline.json"), """{ "languages": ["en", "pl"], "paths": { "films": "films" } }""");
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>
    /// Why: the server's job is knowledge, execution and feedback — every change an agent makes has to
    /// go through human review, so no tool may write, edit or delete a file, and an agent can only use
    /// a tool it is told about.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Offers_the_tools_an_agent_needs_and_none_that_writes_files()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));

        var tools = await mcp.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(Expected, tools.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.All(tools, t => Assert.False(string.IsNullOrWhiteSpace(t.Description), t.Name));
        Assert.DoesNotContain(tools, t => t.Name.Contains("write", StringComparison.Ordinal)
            || t.Name.Contains("edit", StringComparison.Ordinal) || t.Name.Contains("delete", StringComparison.Ordinal));
        Assert.Contains("framesOnly", tools.Single(t => t.Name == "render").JsonSchema.GetRawText(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the server reads only the project, its cache and its films. A path that climbs out with
    /// "..", or names another place outright, is refused before anything is opened — an agent must not
    /// be able to use the server to read or run what lies outside the project.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Refuses_a_path_outside_the_project()
    {
        var outside = Path.Combine(Path.GetTempPath(), "cueline-outside-" + Guid.NewGuid().ToString("N") + ".dll");

        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));

        foreach (var path in new[] { "../outside.dll", Path.Combine("..", "..", "Windows", "notepad.dll"), outside })
        {
            var result = await mcp.CallAsync("list_stories", new() { ["assembly"] = path });

            Assert.True(result.IsError, path);
            Assert.Contains("outside the project", McpHarness.Text(result), StringComparison.Ordinal);
        }

        var project = McpProject.Open(root, assembly: null);

        Assert.Throws<McpException>(() => project.Inside(Path.Combine("films", "..", "..", "x.txt")));
        Assert.Equal(Path.Combine(root, "films", "a", "guide.md"), project.Inside(Path.Combine("films", "a", "guide.md")));
    }

    /// <summary>
    /// Why: a slug or a language reaches a command line. One that starts with a dash would be read as an
    /// option, and one with a separator would name a folder elsewhere; both are refused by shape.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Refuses_a_slug_or_language_that_is_not_one()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));

        var slug = await mcp.CallAsync("render", new() { ["slug"] = "--help" });
        var language = await mcp.CallAsync("read_guide", new() { ["slug"] = "a-story", ["language"] = "../../etc" });

        Assert.True(slug.IsError);
        Assert.Contains("not a story's slug", McpHarness.Text(slug), StringComparison.Ordinal);
        Assert.True(language.IsError);
        Assert.Contains("not a language tag", McpHarness.Text(language), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: when a step fails, the agent fixing the story needs the step's number (as the guide numbers
    /// it, with off-camera work not counted), its place in Story()'s list, its cue, the locator it waited
    /// for, and the line of the story it is written on — taken from the exception on its way out, while
    /// the exception itself still reaches the test framework unchanged.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Describes_the_failed_step_in_a_shape_an_agent_can_act_on()
    {
        var thrown = new TimeoutException(
            "Timeout 2000ms exceeded.\nCall log:\n  - waiting for GetByRole(AriaRole.Button, new() { Name = \"Publish\" })");

        var caught = await Assert.ThrowsAsync<TimeoutException>(() => new PagelessStage().PlayAsync(
        [
            Step.OffCamera(() => Task.CompletedTask),
            Step.Still().Cue("en", "Notes can be published."),
            Step.Do(() => throw thrown).Cue("en", "Click", "Publish.").Cue("pl", "Kliknij Opublikuj."),
        ]));

        Assert.Same(thrown, caught);

        var failure = FailureFile.Describe(caught, "publishing-a-note", null, "frames", FailureFile.ScreenshotFileName);

        Assert.Equal(2, failure.Step);
        Assert.Equal(3, failure.Position);
        Assert.Equal("action", failure.Kind);
        Assert.Equal("Click Publish.", failure.Cue["en"]);
        Assert.Equal("Kliknij Opublikuj.", failure.Cue["pl"]);
        Assert.Equal("TimeoutException", failure.Exception);
        Assert.Equal("GetByRole(AriaRole.Button, new() { Name = \"Publish\" })", failure.Locator);
        Assert.Contains(failure.Source, s => s.Contains(nameof(McpServerTests) + ".cs:", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: read_report hands the agent the last render's log and where it stopped, with the screenshot
    /// as a full path it can open as it stands — the same failure render returns.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Reads_back_the_last_render_and_where_it_stopped()
    {
        var work = Path.Combine(root, ".cueline", "cache", "work", "publishing-a-note");

        Directory.CreateDirectory(work);
        File.WriteAllText(Path.Combine(work, CuelineTools.ReportFileName), "stills     PublishingANote\n");
        File.WriteAllBytes(Path.Combine(work, FailureFile.ScreenshotFileName), [137, 80, 78, 71]);
        FailureFile.Write(
            new FailureDocument(
                Json.FormatVersion, "publishing-a-note", null, "frames", 3, 3, "action",
                new Dictionary<string, string> { ["en"] = "Click Publish." },
                "TimeoutException", "Timeout 2000ms exceeded.", "GetByRole(AriaRole.Button, new() { Name = \"Publish\" })",
                ["Stories/PublishingANote.cs:24"], FailureFile.ScreenshotFileName),
            work);

        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));

        var report = McpHarness.Json(await mcp.CallAsync("read_report", new() { ["slug"] = "publishing-a-note" }));
        var failure = report.GetProperty("failures")[0];

        Assert.Contains("PublishingANote", report.GetProperty("report").GetString(), StringComparison.Ordinal);
        Assert.Equal(3, failure.GetProperty("step").GetInt32());
        Assert.Equal("Click Publish.", failure.GetProperty("cue").GetProperty("en").GetString());
        Assert.Equal("Stories/PublishingANote.cs:24", failure.GetProperty("source")[0].GetString());
        Assert.Equal(Path.Combine(work, FailureFile.ScreenshotFileName), failure.GetProperty("screenshot").GetString());
    }

    /// <summary>
    /// Why: an agent writes a story from the house rules and the project's own settings, so the server
    /// hands it the rules, the README, the cueline.json schema and the project's cueline.json, and a
    /// prompt that names the feature and every language the project ships.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Hands_out_the_house_rules_the_schema_and_a_prompt_for_a_new_story()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));
        var cancel = TestContext.Current.CancellationToken;

        var resources = await mcp.Client.ListResourcesAsync(cancellationToken: cancel);

        Assert.Equal(
            ["cueline://docs/readme", "cueline://docs/writing-stories", "cueline://project/cueline.json", "cueline://schema/cueline.json"],
            resources.Select(r => r.Uri).Order(StringComparer.Ordinal));

        var schema = await mcp.Client.ReadResourceAsync("cueline://schema/cueline.json", cancellationToken: cancel);
        var rules = await mcp.Client.ReadResourceAsync("cueline://docs/writing-stories", cancellationToken: cancel);

        using (var parsed = JsonDocument.Parse(Text(schema)))
            Assert.True(parsed.RootElement.TryGetProperty("properties", out _));

        Assert.Contains("frames", Text(rules), StringComparison.Ordinal);

        var prompt = await mcp.Client.GetPromptAsync(
            "write_story", new Dictionary<string, object?> { ["feature"] = "exporting a report as CSV" }, cancellationToken: cancel);
        var said = string.Join("\n", prompt.Messages.Select(m => m.Content).OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(t => t.Text));

        Assert.Contains("exporting a report as CSV", said, StringComparison.Ordinal);
        Assert.Contains("en, pl", said, StringComparison.Ordinal);
        Assert.Contains("No AI looks for selectors during recording", said, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a story that does not compile cannot play, so render returns the compiler's errors, once
    /// each, without the project-file suffix MSBuild repeats on every line.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Picks_the_compiler_errors_out_of_a_build_log()
    {
        const string log =
            "  Determining projects to restore...\n" +
            "C:\\p\\Stories\\A.cs(12,9): error CS0103: The name 'Notes' does not exist in the current context [C:\\p\\P.csproj]\n" +
            "C:\\p\\Stories\\A.cs(12,9): error CS0103: The name 'Notes' does not exist in the current context [C:\\p\\P.csproj]\n" +
            "C:\\p\\Stories\\B.cs(3,1): warning CS8019: Unnecessary using directive. [C:\\p\\P.csproj]\n";

        var errors = CuelineTools.BuildErrors(new ChildResult(1, log, log, false, TimeSpan.Zero));

        Assert.Equal(["C:\\p\\Stories\\A.cs(12,9): error CS0103: The name 'Notes' does not exist in the current context"], errors);
    }

    /// <summary>
    /// Why: the build before a render has to remake the assembly that will be played. A Release build
    /// rebuilt as Debug would leave the render playing yesterday's code.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Builds_the_configuration_and_framework_the_assembly_was_built_for()
    {
        var release = Path.Combine(root, "Tests", "bin", "Release", "net10.0", "Tests.dll");
        var elsewhere = Path.Combine(root, "out", "Tests.dll");

        Assert.Equal(["-c", "Release", "-f", "net10.0"], CuelineTools.BuildOptionsFor(release));
        Assert.Empty(CuelineTools.BuildOptionsFor(elsewhere));
    }

    /// <summary>
    /// Why: an agent connected to the server has no repository to open, so the guide for agents comes
    /// with the tool — every part of docs/agent-guide under cueline://docs/agent-guide/&lt;part&gt; — and the
    /// make_scene prompt hands over the scene rules with the project's own frame rate in them.
    /// </summary>
    [Fact]
    public async Task Hands_out_the_agent_guide_and_a_prompt_for_a_scene_that_records_smoothly()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));
        var cancel = TestContext.Current.CancellationToken;

        var templates = await mcp.Client.ListResourceTemplatesAsync(cancellationToken: cancel);

        Assert.Contains(templates, t => t.UriTemplate == "cueline://docs/agent-guide/{part}");
        Assert.Equal(
            ["01-writing-stories", "02-scenes-and-animations", "03-render-and-checks", "04-mcp", "05-a-film-from-pictures", "05-a-film-from-pictures-pl", "readme"],
            CuelineServer.GuideParts);

        foreach (var part in CuelineServer.GuideParts)
        {
            var page = await mcp.Client.ReadResourceAsync("cueline://docs/agent-guide/" + part, cancellationToken: cancel);

            Assert.StartsWith("# ", Text(page), StringComparison.Ordinal);
        }

        var scenes = Text(await mcp.Client.ReadResourceAsync("cueline://docs/agent-guide/02-scenes-and-animations", cancellationToken: cancel));

        Assert.Contains("transform", scenes, StringComparison.Ordinal);
        Assert.Contains("--strict", scenes, StringComparison.Ordinal);

        await Assert.ThrowsAnyAsync<McpException>(
            async () => await mcp.Client.ReadResourceAsync("cueline://docs/agent-guide/99-nothing", cancellationToken: cancel));

        var prompt = await mcp.Client.GetPromptAsync(
            "make_scene", new Dictionary<string, object?> { ["scene"] = "a diagram whose lines light up" }, cancellationToken: cancel);
        var said = string.Join("\n", prompt.Messages.Select(m => m.Content).OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(t => t.Text));

        Assert.Contains("a diagram whose lines light up", said, StringComparison.Ordinal);
        Assert.Contains("30 frames a second", said, StringComparison.Ordinal);
        Assert.Contains("33.33 ms", said, StringComparison.Ordinal);
        Assert.Contains("SMIL", said, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the README is only the front page and the rest of the documentation is in docs/, which an
    /// agent connected to the server cannot open, so cueline://docs/readme hands over the README and
    /// every page of docs/ after it, in the order of the index.
    /// </summary>
    [Fact]
    public async Task Hands_out_the_readme_with_every_page_of_the_documentation()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(root));
        var cancel = TestContext.Current.CancellationToken;

        var readme = Text(await mcp.Client.ReadResourceAsync("cueline://docs/readme", cancellationToken: cancel));

        Assert.StartsWith("# Cueline", readme, StringComparison.Ordinal);
        Assert.Contains("getting-started.md", CuelineServer.DocumentationPages);
        Assert.Contains("narration.md", CuelineServer.DocumentationPages);
        Assert.DoesNotContain("README.md", CuelineServer.DocumentationPages);
        Assert.Equal("getting-started.md", CuelineServer.DocumentationPages[0]);

        foreach (var page in CuelineServer.DocumentationPages)
            Assert.Contains("<!-- docs/" + page + " -->", readme, StringComparison.Ordinal);

        Assert.Contains("## Pronunciation", readme, StringComparison.Ordinal);
        Assert.Contains("# Recording in Windows Sandbox", readme, StringComparison.Ordinal);
    }

    private static string Text(ModelContextProtocol.Protocol.ReadResourceResult result)
        => string.Join("\n", result.Contents.OfType<ModelContextProtocol.Protocol.TextResourceContents>().Select(c => c.Text));
}

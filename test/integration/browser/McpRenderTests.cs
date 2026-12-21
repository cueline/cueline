using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;

using Cueline.Cli.Mcp;
using Cueline.Tests;

using ModelContextProtocol;

namespace Cueline.Browser.Tests;

/// <summary>
/// The project in test/fixtures/mcp-project, built once for the class: two stories on a local page,
/// one that plays and one that stops on a button the page does not have.
/// </summary>
public sealed class McpFixtureProject : IAsyncLifetime
{
    /// <summary>The fixture's folder, where its cueline.json is.</summary>
    public string Root { get; } = Path.Combine(Repository(), "test", "fixtures", "mcp-project");

    /// <summary>The built story assembly.</summary>
    public string Assembly => Path.Combine(Root, "bin", Configuration, "net10.0", "Cueline.Fixture.Mcp.dll");

    private static string Configuration
        => typeof(McpFixtureProject).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Debug";

    public async ValueTask InitializeAsync()
    {
        // Built here rather than by the solution: its failing story fails under any 'dotnet test'.
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };

        // Against Cueline's own projects as already built, so nothing they hold is compiled again under
        // the tests' feet; no MSBuild node left behind to hold the pipes open.
        foreach (var argument in new[]
        {
            "build", Path.Combine(Root, "Cueline.Fixture.Mcp.csproj"), "-c", Configuration, "--nologo", "-v:q",
            "-nodeReuse:false", "-p:BuildProjectReferences=false",
        })
        {
            start.ArgumentList.Add(argument);
        }

        using var build = Process.Start(start)!;
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(5));

        var output = build.StandardOutput.ReadToEndAsync(limit.Token);
        var errors = build.StandardError.ReadToEndAsync(limit.Token);

        await build.WaitForExitAsync(limit.Token);

        Assert.True(build.ExitCode == 0, $"The fixture did not build:\n{await output}\n{await errors}");
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static string Repository()
    {
        for (var at = new DirectoryInfo(AppContext.BaseDirectory); at is not null; at = at.Parent)
        {
            if (File.Exists(Path.Combine(at.FullName, "Cueline.slnx")))
                return at.FullName;
        }

        throw new InvalidOperationException("Cueline.slnx was not found above the test's folder.");
    }
}

/// <summary>
/// cueline mcp against a real project: the agent's loop — list, read, render, read the guide, and on a
/// failure the step, the locator, the line and a screenshot — with a real browser and a real test run.
/// </summary>
[Collection(BrowserCollection.Name)]
public sealed class McpRenderTests(McpFixtureProject fixture) : IClassFixture<McpFixtureProject>
{
    /// <summary>
    /// Why: an agent starts from the stories that exist and the page objects they use. list_stories reads
    /// them from the built assembly with the file that declares each; read_story returns that file and
    /// the page objects it names; list_page_objects says how each reaches the camera.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Lists_and_reads_the_stories_and_page_objects_of_a_project()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(fixture.Root, fixture.Assembly));

        var listed = McpHarness.Json(await mcp.CallAsync("list_stories")).GetProperty("stories");
        var slugs = listed.EnumerateArray().Select(s => s.GetProperty("slug").GetString()).ToList();

        Assert.Equal(["publishing-a-note", "writing-a-note"], slugs.Order(StringComparer.Ordinal));

        var writing = listed.EnumerateArray().Single(s => s.GetProperty("slug").GetString() == "writing-a-note");

        Assert.EndsWith(Path.Combine("Stories", "WritingANote.cs"), writing.GetProperty("source")[0].GetString(), StringComparison.Ordinal);
        Assert.Equal("Writing a note", writing.GetProperty("titles").GetProperty("en").GetString());

        var story = McpHarness.Json(await mcp.CallAsync("read_story", new() { ["slug"] = "publishing-a-note" }));

        Assert.Contains("Notes.PublishAsync()", story.GetProperty("files")[0].GetProperty("content").GetString(), StringComparison.Ordinal);
        Assert.EndsWith("NotesPage.cs", story.GetProperty("pageObjects")[0].GetProperty("path").GetString(), StringComparison.Ordinal);

        var pages = McpHarness.Json(await mcp.CallAsync("list_page_objects"));
        var notes = pages.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "NotesPage");

        Assert.Equal("inheritance", notes.GetProperty("style").GetString());
    }

    /// <summary>
    /// Why: render with framesOnly is the agent's quick loop — one browser run, no speech — and it must
    /// say that it succeeded, which guide it wrote, and report progress while it runs; read_guide then
    /// returns what the guide says.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Renders_frames_only_and_reads_back_the_guide()
    {
        var progress = new Collected();

        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(fixture.Root, fixture.Assembly));

        var rendered = McpHarness.Json(await mcp.CallAsync(
            "render", new() { ["slug"] = "writing-a-note", ["build"] = false }, progress));

        Assert.True(rendered.GetProperty("success").GetBoolean(), rendered.GetProperty("output").GetString());
        Assert.Equal("frames-only", rendered.GetProperty("mode").GetString());

        var guide = rendered.GetProperty("guides")[0];

        Assert.Equal("en", guide.GetProperty("language").GetString());
        Assert.True(guide.GetProperty("writtenByThisRun").GetBoolean());
        Assert.NotEmpty(progress.Messages);

        var read = McpHarness.Json(await mcp.CallAsync("read_guide", new() { ["slug"] = "writing-a-note" }));

        Assert.Contains("Type a title.", read.GetProperty("markdown").GetString(), StringComparison.Ordinal);
        var pictures = read.GetProperty("pictures").EnumerateArray().Select(p => Path.GetFileName(p.GetString())).ToList();

        Assert.Contains("step-01.png", pictures);
        Assert.Contains("step-03.png", pictures);
    }

    /// <summary>
    /// Why: when a step fails — here a button the page does not have — render must hand the agent what it
    /// needs to fix the code without reading a log: the step's number and cue, the locator it waited for,
    /// the exception, the line of the story the step is written on, and a screenshot of the page.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Returns_where_a_failed_render_stopped()
    {
        await using var mcp = await McpHarness.StartAsync(CuelineServer.Options(fixture.Root, fixture.Assembly));

        var rendered = McpHarness.Json(await mcp.CallAsync(
            "render", new() { ["slug"] = "publishing-a-note", ["build"] = false }));

        Assert.False(rendered.GetProperty("success").GetBoolean());
        Assert.Contains("did not play", rendered.GetProperty("error").GetString(), StringComparison.Ordinal);

        var failure = rendered.GetProperty("failure");

        Assert.Equal(3, failure.GetProperty("step").GetInt32());
        Assert.Equal("Click Publish.", failure.GetProperty("cue").GetProperty("en").GetString());
        Assert.Equal("TimeoutException", failure.GetProperty("exception").GetString());
        Assert.Contains("Publish", failure.GetProperty("locator").GetString(), StringComparison.Ordinal);
        Assert.EndsWith(
            Path.Combine("Stories", "PublishingANote.cs") + ":24",
            failure.GetProperty("source").EnumerateArray().Last().GetString(),
            StringComparison.Ordinal);
        Assert.True(File.Exists(failure.GetProperty("screenshot").GetString()));
    }

    private sealed class Collected : IProgress<ProgressNotificationValue>
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public void Report(ProgressNotificationValue value)
        {
            if (value.Message is { } message)
                Messages.Enqueue(message);
        }
    }
}

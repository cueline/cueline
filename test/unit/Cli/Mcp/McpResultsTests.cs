using Cueline.Artifacts;
using Cueline.Cli.Mcp;

using ModelContextProtocol;

namespace Cueline.Tests;

/// <summary>
/// What the MCP render tool hands back to the agent: the output kept short, the step that failed, the
/// next thing to do, and the page objects it may reuse.
/// </summary>
public sealed class McpResultsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public McpResultsTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_run_that_worked_says_what_comes_next_for_a_guide_and_for_a_film()
    {
        var done = Run(0);

        Assert.Contains("read_guide", CuelineTools.Next(done, [], framesOnly: true), StringComparison.Ordinal);
        Assert.Contains("The film is made", CuelineTools.Next(done, [], framesOnly: false), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the agent fixes what failed, so it is told which step and where to look — and a run that
    /// was stopped or failed without a step is told so, not left to guess.
    /// </summary>
    [Fact]
    public void A_run_that_failed_points_at_the_step_or_at_what_to_read()
    {
        var failed = Run(1);
        var onStep = RenderFailure.From(Failure(step: 4), _root);
        var offCamera = RenderFailure.From(Failure(step: null), _root);

        Assert.StartsWith("Step 4 failed.", CuelineTools.Next(failed, [onStep], framesOnly: true), StringComparison.Ordinal);
        Assert.StartsWith("Step (off camera) failed.", CuelineTools.Next(failed, [offCamera], framesOnly: true), StringComparison.Ordinal);
        Assert.Contains("timeoutSeconds", CuelineTools.Next(Run(-1, timedOut: true), [], framesOnly: false), StringComparison.Ordinal);
        Assert.Contains("doctor", CuelineTools.Next(failed, [], framesOnly: false), StringComparison.Ordinal);
    }

    [Fact]
    public void Output_is_kept_short_and_trimmed()
    {
        var output = CuelineTools.Output(Run(3, output: "line\n\n"));
        var huge = CuelineTools.Limited(new string('x', 300_000));

        Assert.Equal(new CommandOutput(3, false, "line"), output);
        Assert.EndsWith("\n…", huge, StringComparison.Ordinal);
        Assert.True(huge.Length < 300_000);
        Assert.Equal("short", CuelineTools.Limited("short"));
    }

    [Fact]
    public void Keeps_the_whole_output_in_a_report_beside_the_run()
    {
        var work = Path.Combine(_root, "work");

        var log = CuelineTools.Keep(work, ["render", "a-story"], Run(1, timedOut: true, output: "everything it said"));

        Assert.Equal(Path.Combine(work, CuelineTools.ReportFileName), log);
        var kept = File.ReadAllText(log);
        Assert.StartsWith("cueline render a-story\nexit code 1 (stopped: time limit)", kept, StringComparison.Ordinal);
        Assert.EndsWith("everything it said", kept, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a story filmed per language fails in each language's own folder. Every failure is read —
    /// the story's and each language's — and cleared before the next render, so an old one is never
    /// reported as new.
    /// </summary>
    [Fact]
    public void Reads_and_clears_the_failures_of_the_story_and_of_each_language()
    {
        var work = Path.Combine(_root, "work");
        FailureFile.Write(Failure(step: 1), work);
        FailureFile.Write(Failure(step: 2) with { Language = "pl" }, Path.Combine(work, "pl"));

        Assert.Equal([1, 2], CuelineTools.Failures(work).Select(f => f.Step));

        CuelineTools.ClearFailures(work);

        Assert.Empty(CuelineTools.Failures(work));
        Assert.Empty(CuelineTools.Failures(Path.Combine(_root, "nothing")));
    }

    [Theory]
    [InlineData("a-story")]
    [InlineData("A-Story")]
    [InlineData("v2_4_new")]
    [InlineData("x")]
    public void A_slug_is_taken(string slug) => Assert.Equal(slug, CuelineTools.RequireSlug(slug).Value);

    /// <summary>
    /// Why: the slug names a film and a work folder, goes on a command line and fills {story} in
    /// "test.command", which a shell runs — so a dot, a separator, a leading dash and anything a shell
    /// reads (an ampersand, a semicolon, a pipe, $( ), %VAR%, a quote, a space, a line break) is refused.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("v2.4_new")]
    [InlineData("../evil")]
    [InlineData("a/b")]
    [InlineData("-dash")]
    [InlineData("a&calc")]
    [InlineData("a;rm -rf x")]
    [InlineData("a|b")]
    [InlineData("$(id)")]
    [InlineData("%PATH%")]
    [InlineData("a\"b")]
    [InlineData("a b")]
    [InlineData("a\n")]
    public void Anything_but_a_slug_is_refused(string slug)
        => Assert.Throws<McpException>(() => CuelineTools.RequireSlug(slug));

    [Fact]
    public void A_language_is_written_the_canonical_way_or_refused()
    {
        Assert.Equal("pt-BR", CuelineTools.Language("PT_br"));
        Assert.Throws<McpException>(() => CuelineTools.Language("portuguese"));
    }

    [Fact]
    public void A_build_that_failed_names_its_errors_and_what_to_do()
    {
        var result = RenderResult.BuildFailed("a-story", ["CS1002: ; expected"], "output", timedOut: false);

        Assert.False(result.Success);
        Assert.Equal(("build", -1), (result.Mode, result.ExitCode));
        Assert.Equal(["CS1002: ; expected"], result.BuildErrors);
        Assert.Contains("Fix the build errors", result.Next, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: the agent reuses page objects instead of writing new ones, so all three ways of writing one
    /// are found — inheriting PlaywrightPageObject, taking an ICamera, or any class in a Pages folder — and a test
    /// class in that folder is not one.
    /// </summary>
    [Fact]
    public void Finds_page_objects_written_each_of_the_three_ways()
    {
        File.WriteAllText(Path.Combine(_root, "cueline.json"), """{ "languages": ["en"] }""");
        Write("Pages/Login.cs", "namespace Shop.Pages; public sealed class LoginPage(IPlaywrightStage stage) : PlaywrightPageObject(stage) { }");
        Write("Pages/Plain.cs", "namespace Shop.Pages; public sealed class Basket { }\npublic sealed class Films : PlaywrightStoryTest { }");
        Write("Camera.cs", "namespace Shop; public sealed class Search(ICamera camera) { }");
        Write("Other.cs", "namespace Shop; public sealed class Helper { }");

        var found = McpProject.Open(_root, null).PageObjects().Select(p => (p.Name, p.Style)).Order().ToList();

        Assert.Equal([("Basket", "page"), ("LoginPage", "inheritance"), ("Search", "composition")], found);
    }

    /// <summary>
    /// Why: Selenium and desktop projects write page objects too — a SeleniumPageObject or a DesktopObject
    /// outside Pages is one, and a Selenium or desktop story inside Pages is not.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_selenium_and_desktop_page_objects_and_leaves_their_stories_out()
    {
        File.WriteAllText(Path.Combine(_root, "cueline.json"), """{ "languages": ["en"] }""");
        Write("Search.cs", "namespace Shop; public sealed class SearchPage(ISeleniumStage stage) : SeleniumPageObject(stage) { }");
        Write("Main.cs", "namespace Shop; public sealed class MainWindow(IDesktopStage stage) : DesktopObject(stage) { }");
        Write("Pages/Stories.cs", "namespace Shop.Pages; public sealed class Web : SeleniumStoryTest { }\npublic sealed class Desk : DesktopStoryTest { }");

        var found = McpProject.Open(_root, null).PageObjects().Select(p => (p.Name, p.Style)).Order().ToList();

        Assert.Equal([("MainWindow", "inheritance"), ("SearchPage", "inheritance")], found);
    }

    [Fact]
    public void Finds_where_a_class_is_declared_in_its_own_namespace_first()
    {
        File.WriteAllText(Path.Combine(_root, "cueline.json"), """{ "languages": ["en"] }""");
        var ours = Write("A/Search.cs", "namespace Shop.A; public sealed class Search { }");
        Write("B/Search.cs", "namespace Shop.B; public sealed class Search { }");

        var project = McpProject.Open(_root, null);

        Assert.Equal(2, project.Declaring("Search", null).Count);
        Assert.Single(project.Declaring("Search", "Shop.A.Search"));
        Assert.EndsWith(Path.Combine("A", "Search.cs"), project.Declaring("Search", "Shop.A.Search")[0], StringComparison.Ordinal);
        Assert.Equal(2, project.Declaring("Search", "Elsewhere.Search").Count);
        Assert.NotEmpty(ours);
    }

    private string Write(string relative, string text)
    {
        var path = Path.Combine(_root, relative);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);

        return path;
    }

    private static ChildResult Run(int exitCode, bool timedOut = false, string output = "")
        => new(exitCode, output, output, timedOut, TimeSpan.FromSeconds(2));

    private static FailureDocument Failure(int? step)
        => FailureFile.Describe(new InvalidOperationException("broken"), "a-story", null, "frames", null) with { Step = step };
}

using System.Text.Json;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>
/// What <c>cueline stories</c> and <c>cueline doctor</c> say about stories against cueline.json, for the
/// projects the build-time analyzer does not see — the same checks, codes and words.
/// </summary>
public sealed class StoryProblemsTests : IDisposable
{
    private const string Json = """
        {
          "meta": {
            "category": { "required": true, "values": ["company", "customers"] },
            "menuOrder": { "type": "int", "default": 0 }
          },
          "lines": {
            "help": { "default": true },
            "internals": { "meta": { "category": { "required": false } } }
          }
        }
        """;

    private readonly string root = Path.Combine(Path.GetTempPath(), "cueline-story-problems-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Why: a project whose stories are not in a .NET assembly — or a build with the analyzer off —
    /// must hear exactly what the analyzer would have said: one checker, not two that drift. The same
    /// stories through both give the same codes and the same messages.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task The_command_line_says_what_the_analyzer_says()
    {
        var built = await StoryAnalyzerTests.AnalyzeAsync(Json, """
            public sealed class AddCompany { STEPS }
            [CuelineStory(Line = "internal")] public sealed class Lost { STEPS }
            [CuelineMeta("category", "klienci")] [CuelineMeta("menuOrder", "ten")] [CuelineMeta("categroy", "x")]
            [CuelineStory(Order = 30)] public sealed class First { STEPS }
            [CuelineMeta("category", "company")] [CuelineStory(Order = 30)] public sealed class Second { STEPS }
            [CuelineStory(Line = "internals")] public sealed class Internal { STEPS }
            """);

        var said = StoryProblems.For(Config(Json),
        [
            new CheckedStory("add-company", null, 0, new Dictionary<string, string>()),
            new CheckedStory("lost", "internal", 0, new Dictionary<string, string>()),
            new CheckedStory("first", null, 30, new Dictionary<string, string> { ["category"] = "klienci", ["menuOrder"] = "ten", ["categroy"] = "x" }),
            new CheckedStory("second", null, 30, new Dictionary<string, string> { ["category"] = "company" }),
            new CheckedStory("internal", "internals", 0, new Dictionary<string, string>()),
        ]);

        Assert.Equal(
            built.Select(d => $"{d.Id} {d.GetMessage()}").Order(StringComparer.Ordinal),
            said.Select(p => p.ToString()).Order(StringComparer.Ordinal));
        Assert.Equal(["CUE001", "CUE002", "CUE003", "CUE004", "CUE020", "CUE021"], said.Select(p => p.Code).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Why: tests in another language say what their stories say about themselves in stories.json; the
    /// optional "meta" there is what cueline stories checks, and a stories.json without it reads as before.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Stories_json_carries_meta_for_the_check()
    {
        var path = Write("stories.json", """
            { "cueline": "0.1", "stories": [
              { "slug": "add-company", "meta": { "category": "company" } },
              { "slug": "plain" } ] }
            """);

        var listed = Artifacts.Json.Read<StoriesDocument>(path);

        Assert.Equal("company", listed.Stories[0].Meta!["category"]);
        Assert.Null(listed.Stories[1].Meta);
    }

    /// <summary>
    /// Why: doctor has no stories to read, but it can say the declarations themselves are wrong (CUE005)
    /// before a build trips on every story — once per problem, not once per line that repeats it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Doctor_names_a_declaration_that_contradicts_itself()
    {
        Write(ProjectConfig.FileName, """
            { "meta": { "menuOrder": { "type": "int", "default": "first" } },
              "lines": { "a": {}, "b": {} } }
            """);
        var output = new StringWriter();

        await Doctor.RunAsync(root, output);

        var lines = output.ToString().Split('\n').Where(l => l.Contains("CUE005", StringComparison.Ordinal)).ToList();

        Assert.Single(lines);
        Assert.Contains("\"default\": \"first\", which is not an int", lines[0], StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a project that declares no meta — every project until now — has nothing to hear: no problem,
    /// whatever its stories say and whatever Order they share.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void A_project_without_meta_or_lines_has_no_problems()
        => Assert.Empty(StoryProblems.For(new ProjectConfig(),
        [
            new CheckedStory("a", null, 1, new Dictionary<string, string> { ["anything"] = "goes" }),
            new CheckedStory("b", null, 1, new Dictionary<string, string>()),
        ]));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    private static readonly JsonSerializerOptions Reading = new() { PropertyNameCaseInsensitive = true };

    private static ProjectConfig Config(string json)
        => JsonSerializer.Deserialize<ProjectConfig>(json, Reading)!;

    private string Write(string name, string text)
    {
        Directory.CreateDirectory(root);

        var path = Path.Combine(root, name);

        File.WriteAllText(path, text);

        return path;
    }
}

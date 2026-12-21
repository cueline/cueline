extern alias analyzers;

using System.Collections.Immutable;
using System.Text;

using Cueline.Artifacts;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

using StoryAnalyzer = analyzers::Cueline.Analyzers.StoryAnalyzer;

namespace Cueline.Tests;

/// <summary>
/// The build-time analyzer: stories compiled in memory against Cueline, with a cueline.json handed
/// in as the additional file the package's buildTransitive targets add.
/// </summary>
public sealed class StoryAnalyzerTests
{
    private const string Usings = "using System.Collections.Generic;\nusing Cueline;\n";

    private const string Steps = "public IEnumerable<Step> Story() { yield break; }";

    private const string Categories = """
        {
          // what a story says about itself
          "meta": {
            "category": { "required": true, "values": ["company", "customers"] },
            "menuOrder": { "type": "int", "default": 0 },
          },
        }
        """;

    /// <summary>
    /// Why: the analyzer cannot reference Cueline.Artifacts (net10) and reads the keys of cueline.json
    /// from a table generated from <see cref="ConfigKeys"/> — the one source of truth. This holds the two
    /// together: a key added to <see cref="ProjectConfig"/> fails here until the table is regenerated
    /// (run the tests once with REGENERATE_KEY_TABLE=1, which writes it).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_analyzers_key_table_is_generated_from_ConfigKeys()
    {
        var path = Path.Combine(RepositoryRoot(), "src", "core", "Cueline.Analyzers", "GeneratedSettingKeys.cs");
        var expected = GeneratedTable();

        if (Environment.GetEnvironmentVariable("REGENERATE_KEY_TABLE") == "1")
            File.WriteAllText(path, expected);

        var actual = File.ReadAllText(path).ReplaceLineEndings("\n");

        Assert.True(
            actual == expected,
            $"{path} is not what ConfigKeys says. Run the tests with REGENERATE_KEY_TABLE=1 to write it, and commit it.");
    }

    /// <summary>
    /// Why: a story that leaves out a meta cueline.json requires has to fail the build at the class
    /// (CUE001), with the name and the values it takes — the catalogue it feeds cannot place it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_story_without_a_required_meta_is_an_error()
    {
        var found = await AnalyzeAsync(Categories, "public sealed class AddCompany { " + Steps + " }");

        var error = Assert.Single(found);
        Assert.Equal("CUE001", error.Id);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("Story \"add-company\" has no meta \"category\"", error.GetMessage(), StringComparison.Ordinal);
        Assert.Contains("company, customers", error.GetMessage(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a misspelt meta name is otherwise carried to the catalogue silently; once "meta" declares
    /// names, one it does not declare is an error on that attribute, with the name it most likely meant (CUE002).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task An_undeclared_meta_is_an_error_with_a_suggestion()
    {
        var found = await AnalyzeAsync(Categories, """
            [CuelineMeta("category", "company")]
            [CuelineMeta("categroy", "company")]
            public sealed class AddCompany { STEPS }
            """);

        var error = Assert.Single(found);
        Assert.Equal("CUE002", error.Id);
        Assert.Contains("Did you mean \"category\"?", error.GetMessage(), StringComparison.Ordinal);
        Assert.Contains("categroy", error.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(error.Location.SourceSpan), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a value outside the declared "values" (CUE003) and a value not of the declared type (CUE004)
    /// are each said on the attribute that has them, listing what is allowed.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_value_outside_the_values_or_of_the_wrong_type_is_an_error()
    {
        var found = await AnalyzeAsync(Categories, """
            [CuelineMeta("category", "klienci")]
            [CuelineMeta("menuOrder", "ten")]
            public sealed class AddCompany { STEPS }
            """);

        Assert.Equal(["CUE003", "CUE004"], found.Select(d => d.Id).Order(StringComparer.Ordinal));
        Assert.Contains("Allowed: company, customers", found.Single(d => d.Id == "CUE003").GetMessage(), StringComparison.Ordinal);
        Assert.Contains("an int", found.Single(d => d.Id == "CUE004").GetMessage(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a project without "meta" — every project until now — must build exactly as before: any
    /// meta goes, and nothing is required.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Without_meta_declarations_anything_goes()
    {
        var found = await AnalyzeAsync("{ \"languages\": [\"en\"] }", """
            [CuelineMeta("whatever", "anything")]
            [CuelineStory(Order = 1)]
            public sealed class One { STEPS }
            [CuelineStory(Order = 1)]
            public sealed class Two { STEPS }
            """);

        Assert.Empty(found);
    }

    /// <summary>
    /// Why: a line overrides a declaration field by field, and each story is checked by its own line —
    /// "required": false in "internals" frees that line's stories and nobody else's; the type and the
    /// values the line does not mention stay the file's.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Each_story_is_checked_by_its_own_line()
    {
        const string json = """
            {
              "meta": { "category": { "required": true, "values": ["company", "customers"] } },
              "lines": {
                "help": { "default": true },
                "internals": { "meta": { "category": { "required": false } } }
              }
            }
            """;

        var found = await AnalyzeAsync(json, """
            [CuelineStory(Line = "internals")]
            public sealed class Internal { STEPS }
            [CuelineStory(Line = "internals")]
            [CuelineMeta("category", "other")]
            public sealed class InternalWrong { STEPS }
            public sealed class InTheDefaultLine { STEPS }
            """);

        Assert.Equal(2, found.Length);
        Assert.Contains(found, d => d.Id == "CUE001" && d.GetMessage().Contains("\"in-the-default-line\"", StringComparison.Ordinal)
            && d.GetMessage().Contains("line \"help\"", StringComparison.Ordinal));
        Assert.Contains(found, d => d.Id == "CUE003" && d.GetMessage().Contains("\"internal-wrong\"", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: a misspelt [CuelineSetting] key, or a key one story may not set, is caught while typing
    /// (CUE010) — and needs no cueline.json, since the keys are Cueline's own. A value a number or a
    /// switch cannot take is CUE011.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Settings_are_checked_against_the_keys_even_without_a_file()
    {
        var found = await AnalyzeAsync(json: null, """
            [CuelineSetting("look.higlight", "outline")]
            [CuelineSetting("paths.cache", "elsewhere")]
            [CuelineSetting("capture.width", "wide")]
            [CuelineSetting("guide.html", "yes")]
            [CuelineSetting("look.bumper", "{ seconds")]
            [CuelineSetting("look.watermark.opacity", "0.4")]
            public sealed class Settings { STEPS }
            """);

        Assert.Equal(["CUE010", "CUE010", "CUE011", "CUE011", "CUE011"], found.Select(d => d.Id).Order(StringComparer.Ordinal));
        Assert.Contains(found, d => d.GetMessage().Contains("Did you mean \"look.highlight\"?", StringComparison.Ordinal));
        Assert.Contains(found, d => d.GetMessage().Contains("cannot set it", StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: a story that names a line cueline.json does not have would only fail when it is filmed;
    /// the build says it at the Line argument, with the line it most likely meant (CUE020).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task An_unknown_line_is_an_error_at_the_argument()
    {
        var found = await AnalyzeAsync("{ \"lines\": { \"internals\": {}, \"help\": {} } }", """
            [CuelineStory(Line = "internal")]
            public sealed class Story1 { STEPS }
            """);

        var error = Assert.Single(found);
        Assert.Equal("CUE020", error.Id);
        Assert.Contains("Did you mean \"internals\"?", error.GetMessage(), StringComparison.Ordinal);
        Assert.StartsWith("Line", error.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString(error.Location.SourceSpan), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: in a project with lines a story's Order is its {number}; two stories of one line with the
    /// same Order would get one number (CUE021). Stories of different lines, and Order 0, may repeat.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Two_stories_of_one_line_with_one_order_are_an_error()
    {
        var found = await AnalyzeAsync("{ \"lines\": { \"help\": { \"default\": true }, \"admin\": {} } }", """
            [CuelineStory(Order = 30)] public sealed class First { STEPS }
            [CuelineStory(Order = 30)] public sealed class Second { STEPS }
            [CuelineStory(Order = 30, Line = "admin")] public sealed class Elsewhere { STEPS }
            public sealed class NoOrder { STEPS }
            public sealed class NoOrderEither { STEPS }
            """);

        var error = Assert.Single(found);
        Assert.Equal("CUE021", error.Id);
        Assert.Contains("\"first\" and \"second\" in line \"help\" have the same Order 30", error.GetMessage(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a declaration that contradicts itself — a default not of its type or not among its values,
    /// an unknown type — would quietly hand every story a wrong value; it is said once, at the file (CUE005).
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task A_declaration_that_contradicts_itself_is_an_error_at_the_file()
    {
        var found = await AnalyzeAsync("""
            { "meta": {
                "menuOrder": { "type": "int", "default": "first" },
                "audience": { "values": ["a", "b"], "default": "c" },
                "flag": { "type": "boolean" } } }
            """, "public sealed class AStory { " + Steps + " }");

        Assert.Equal(3, found.Count(d => d.Id == "CUE005"));
        Assert.All(found, d => Assert.EndsWith("cueline.json", d.Location.GetLineSpan().Path, StringComparison.Ordinal));
    }

    /// <summary>
    /// Why: only classes that tell a story are checked — a helper with a [CuelineMeta] by accident, an
    /// abstract base — and a story on a base class of the project's own is found as the run finds it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Only_stories_are_checked_and_inherited_story_methods_count()
    {
        var found = await AnalyzeAsync(Categories, """
            public abstract class Base { STEPS }
            public sealed class Inherits : Base { }
            public sealed class NotAStory { }
            """);

        var error = Assert.Single(found);
        Assert.Contains("\"inherits\"", error.GetMessage(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: <c>cueline stories</c> and the analyzer run one checker; a story read with the project's
    /// settings gets the declared defaults filled in for its line, so steps.json and the catalogue see them.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reading_a_story_with_the_project_fills_in_the_defaults_of_its_line()
    {
        var config = System.Text.Json.JsonSerializer.Deserialize<ProjectConfig>(
            """
            {
              "meta": { "menuOrder": { "type": "int", "default": 0 }, "audience": { "default": "everyone" } },
              "lines": { "admin": { "meta": { "audience": { "default": "admins" } } } }
            }
            """,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var plain = StoryReader.Read(typeof(SaysNothing), config);
        var admin = StoryReader.Read(typeof(InAdmin), config);

        Assert.Equal("0", plain.Meta["menuOrder"]);
        Assert.Equal("everyone", plain.Meta["audience"]);
        Assert.Equal("admins", admin.Meta["audience"]);
        Assert.Equal("7", admin.Meta["menuOrder"]);
        Assert.Empty(StoryReader.Read(typeof(SaysNothing)).Meta);
    }

    private sealed class SaysNothing
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    [CuelineStory(Line = "admin")]
    [CuelineMeta("menuOrder", "7")]
    private sealed class InAdmin
    {
        private IEnumerable<Step> Story() => [Step.Still().Cue("en", "Something.")];
    }

    internal static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string? json, string source)
    {
        var tree = CSharpSyntaxTree.ParseText(Usings + source.Replace("STEPS", Steps, StringComparison.Ordinal));
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(p => Path.GetFileName(p) is var name && (name.StartsWith("System.", StringComparison.Ordinal) || name is "netstandard.dll" or "mscorlib.dll"))
            .Append(typeof(Step).Assembly.Location)
            .Append(typeof(ProjectConfig).Assembly.Location)
            .Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create(
            "Stories", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));

        ImmutableArray<AdditionalText> files = json is null ? [] : [new Additional(Path.Combine(Path.GetTempPath(), "project", "cueline.json"), json)];

        return await compilation
            .WithAnalyzers([new StoryAnalyzer()], new AnalyzerOptions(files))
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    private static string GeneratedTable()
    {
        var table = new StringBuilder();

        table.Append("""
            // <auto-generated>
            // Every key of cueline.json, from Cueline.Artifacts' ConfigKeys — the one source of truth — for the
            // analyzer, which cannot reference it. Written by StoryAnalyzerTests with REGENERATE_KEY_TABLE=1;
            // the same test fails when it no longer matches. Do not edit.
            // </auto-generated>
            using Cueline.Artifacts;

            namespace Cueline.Analyzers;

            internal static class GeneratedSettingKeys
            {
                public static readonly System.Collections.Generic.IReadOnlyList<SettingKey> All = new SettingKey[]
                {

            """.ReplaceLineEndings("\n"));

        foreach (var key in ConfigKeys.Settings)
            table.Append($"        new(\"{key.Path}\", SettingKind.{key.Kind}, SettingReach.{key.Reach}),\n");

        table.Append("    };\n}\n");

        return table.ToString();
    }

    private static string RepositoryRoot() => SourceTree.Root;

    private sealed class Additional(string path, string text) : AdditionalText
    {
        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }
}

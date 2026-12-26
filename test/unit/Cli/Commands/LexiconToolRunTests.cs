using System.Runtime.Loader;

using Cueline.Artifacts;
using Cueline.Cli.Commands;
using Cueline.Render;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cueline.Tests;

/// <summary>
/// <c>cueline lexicon</c> as the command line runs it: one of <c>show</c>, <c>check</c> and <c>pls</c>
/// for the project found from the current folder, and the usage when it is none of them. The current
/// folder is the process's own, so these tests run alone.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed class LexiconToolRunTests : IDisposable
{
    private const string Project = """
        {
          "languages": ["pl", "en"],
          "voices": {
            "pl": { "engine": "piper", "voice": "pl_PL-gosia-medium" },
            "en": { "engine": "piper", "voice": "en_US-amy-medium" }
          },
          "lexicon": {
            "pl": {
              "Zorbic": "Zorpik",
              "NIP": { "spell": true },
              "Page Object": { "lang": "en-US" }
            }
          }
        }
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    public LexiconToolRunTests()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), Project);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
        }
        catch (UnauthorizedAccessException)
        {
            // A story assembly that was loaded stays loaded, and Windows keeps its file; the temp folder is cleared later.
        }
    }

    [Fact]
    public void Show_prints_what_the_first_languages_voice_is_sent()
    {
        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        var code = LexiconTool.Run(["show", "Otwórz Zorbic."], output);

        Assert.Equal(0, code);
        Assert.Contains("engine     piper · pl_PL-gosia-medium · pl", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Zorpik", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Show_takes_the_language_engine_and_voice_from_its_options()
    {
        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        var code = LexiconTool.Run(["show", "--lang", "en", "--engine", "piper", "--voice", "en_US-ryan-high", "Hello there."], output);

        Assert.Equal(0, code);
        Assert.Contains("engine     piper · en_US-ryan-high · en", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Show_names_where_a_headword_is_written()
    {
        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        LexiconTool.Run(["show", "Otwórz Zorbic."], output);

        Assert.Contains($"lexicon    Zorbic · {ProjectConfig.FileName}", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Show_without_a_sentence_says_what_is_missing()
    {
        using var console = new ConsoleCapture(_root);

        var thrown = Assert.Throws<RenderException>(() => LexiconTool.Run(["show", "--lang", "pl"], new StringWriter()));

        Assert.Contains("the sentence to show is missing", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Pls_prints_the_first_languages_lexicon_and_tells_what_it_left_out_on_the_error_stream()
    {
        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        var code = LexiconTool.Run(["pls"], output);

        Assert.Equal(0, code);
        Assert.Contains("<grapheme>Zorbic</grapheme>", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("<alias>N I P</alias>", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("pls        'Page Object' is read in en-US", console.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Pls_of_a_language_with_no_words_is_an_empty_lexicon()
    {
        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        LexiconTool.Run(["pls", "--lang", "en"], output);

        Assert.Contains("xml:lang=\"en\"", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("<lexeme>", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(string.Empty, console.Error);
    }

    [Fact]
    public void Pls_of_a_project_with_no_languages_is_in_English()
    {
        File.WriteAllText(
            Path.Combine(_root, ProjectConfig.FileName), """{ "languages": [], "lexicon": { "en": { "Zorbic": "Zorbick" } } }""");

        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        LexiconTool.Run(["pls"], output);

        Assert.Contains("xml:lang=\"en\"", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("<grapheme>Zorbic</grapheme>", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Pls_with_out_writes_the_file_and_says_where()
    {
        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        var code = LexiconTool.Run(["pls", "--lang", "pl", "--out", "words.pls"], output);
        var file = Path.Combine(_root, "words.pls");

        Assert.Equal(0, code);
        Assert.Equal($"pls        {file}{Environment.NewLine}", output.ToString());
        Assert.Contains("<grapheme>Zorbic</grapheme>", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact]
    public void Check_reads_the_cues_of_every_story_in_an_assembly()
    {
        var assembly = Stories("""
            [CuelineStory(Slug = "first")]
            public sealed class First
            {
                private IEnumerable<Step> Story() => new[] { Step.Still().Cue("pl", "Wpisz REGON i NIP.") };
            }

            [CuelineStory(Slug = "second")]
            public sealed class Second
            {
                private IEnumerable<Step> Story() => new[] { Step.Still().Cue("pl", "Kliknij PayPal.") };
            }
            """);

        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        var code = LexiconTool.Run(["check", assembly], output);

        Assert.Equal(0, code);
        Assert.Contains("REGON", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("PayPal", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(" NIP ", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Check_with_a_slug_reads_only_that_story()
    {
        var assembly = Stories("""
            [CuelineStory(Slug = "first")]
            public sealed class First
            {
                private IEnumerable<Step> Story() => new[] { Step.Still().Cue("pl", "Wpisz REGON.") };
            }

            [CuelineStory(Slug = "second")]
            public sealed class Second
            {
                private IEnumerable<Step> Story() => new[] { Step.Still().Cue("pl", "Kliknij PayPal.") };
            }
            """);

        using var console = new ConsoleCapture(_root);
        using var output = new StringWriter();

        LexiconTool.Run(["check", assembly, "second"], output);

        Assert.Contains("PayPal", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("REGON", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Anything_else_prints_the_usage_and_fails()
    {
        using var console = new ConsoleCapture(_root);

        foreach (var options in new[] { Array.Empty<string>(), ["bogus"], ["check"] })
        {
            using var output = new StringWriter();

            Assert.Equal(1, LexiconTool.Run(options, output));
            Assert.Contains("cueline lexicon show \"<sentence>\"", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("cueline lexicon pls --lang <code> [--out file.pls]", output.ToString(), StringComparison.Ordinal);
        }
    }

    /// <summary>Builds a story assembly beside the project file and returns where it is.</summary>
    private string Stories(string source)
    {
        // Only this program's own assemblies: a story assembly an earlier test loaded is in another load
        // context, is also named Stories, and its folder may already be gone (Linux deletes a loaded file).
        var references = AssemblyLoadContext.Default.Assemblies
            .Where(a => !a.IsDynamic && File.Exists(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .ToList();
        var tree = CSharpSyntaxTree.ParseText("using System.Collections.Generic;\nusing Cueline;\n" + source);
        var compilation = CSharpCompilation.Create(
            "Stories", [tree], references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var file = Path.Combine(_root, "Stories.dll");
        var result = compilation.Emit(file);

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        return file;
    }
}

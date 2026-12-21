using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// A built test assembly opened the way the command line opens it: the stories found in it, read with
/// this program's own Cueline types. Run on the Atlas example when it has been built beside these
/// tests (it is, by the solution and by the conformance tests).
/// </summary>
public sealed class StoryAssemblyTests
{
    /// <summary>
    /// Why: cueline render and cueline stories find the stories in a built test assembly; the Atlas example's
    /// two stories are found under their slugs.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_every_story_in_a_built_test_assembly()
    {
        var stories = StoryAssembly.Open(Example()).Stories();

        Assert.Equal(["reading-an-entry", "reading-two-entries"], stories.Keys.Order(StringComparer.Ordinal));
        Assert.All(stories.Values, found => Assert.True(found.Story.PerLanguage));
    }

    /// <summary>
    /// Why: a story compiled against Cueline is read with this program's Cueline. Two copies of Step
    /// would make every check against ours fail in a way that reads like nonsense.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reads_the_stories_with_this_programs_own_cueline()
    {
        var found = StoryAssembly.Open(Example()).Stories()["reading-an-entry"];

        Assert.All(found.Story.Steps, s => Assert.IsType<Step>(s.Step));
    }

    /// <summary>
    /// Why: cueline stories lists the stories by their Order for a person and as JSON for a program.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Lists_the_stories_by_order_for_a_person_and_as_json_for_a_program()
    {
        using var text = new StringWriter();
        using var json = new StringWriter();

        Assert.Equal(0, Stories.Run(Example(), text));
        Assert.Equal(0, Stories.RunJson(Example(), json));

        var listed = text.ToString();
        Assert.True(listed.IndexOf("reading-an-entry", StringComparison.Ordinal) < listed.IndexOf("reading-two-entries", StringComparison.Ordinal));
        Assert.Contains("\"slug\": \"reading-two-entries\"", json.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void An_assembly_that_is_not_there_says_to_build_it()
    {
        var thrown = Assert.Throws<RenderException>(() => StoryAssembly.Open(Path.Combine(Path.GetTempPath(), "cueline-tests", "nothing.dll")));

        Assert.Contains("Build the project", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_that_is_no_assembly_is_said_to_be_unloadable()
    {
        var file = Path.Combine(Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N") + ".dll");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "not an assembly");

        try
        {
            var thrown = Assert.Throws<RenderException>(() => StoryAssembly.Open(file));

            Assert.Contains("could not be loaded", thrown.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Refuses_a_story_no_test_framework_would_run()
    {
        StoryAssembly.RequirePublic(typeof(StoryAssemblyTests));

        var thrown = Assert.Throws<RenderException>(() => StoryAssembly.RequirePublic(typeof(Hidden)));

        Assert.Contains("is not public", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>The example, built in the same configuration as these tests, or the test is skipped.</summary>
    private static string Example()
    {
        var configuration = new DirectoryInfo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)).Parent!.Name;
        var dll = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "fixtures", "atlas", "bin", configuration, "net10.0", "Atlas.Example.dll"));

        Assert.SkipUnless(File.Exists(dll), $"The Atlas example is not built: {dll}");

        return dll;
    }

    private sealed class Hidden;
}

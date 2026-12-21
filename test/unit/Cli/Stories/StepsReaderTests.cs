using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// A story's steps.json read for its film, its languages checked once where it is read: the file is a
/// contract a project's own tests may write, in any language.
/// </summary>
public sealed class StepsReaderTests : IDisposable
{
    private readonly TempFolder _root = new TempFolder().Created();

    public void Dispose() => _root.Dispose();

    /// <summary>
    /// Why: a steps.json written by a third-party writer that names a language which is not a code must
    /// be refused where it is read, naming the file and the value — not fail deep in the cut as a bug in Cueline.
    /// </summary>
    [Fact]
    public void A_steps_file_in_a_language_that_is_not_a_code_is_refused_where_it_is_read()
    {
        var folder = _root.Folder("a-story");
        Json.Write(Steps(["xx_?"], []), folder, StepsFile.FileName);

        var refused = Assert.Throws<RenderException>(() => StepsReader.Read(folder));

        Assert.Contains("steps.json of 'a-story'", refused.Message, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(folder, StepsFile.FileName), refused.Message, StringComparison.Ordinal);
        Assert.Contains("'xx_?', which is not a language code", refused.Message, StringComparison.Ordinal);
        Assert.Contains("\"pt-BR\"", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a step's lines are keyed by language too, and the lexicon check parses those keys.</summary>
    [Fact]
    public void A_steps_line_in_a_language_that_is_not_a_code_is_refused()
    {
        var folder = _root.Folder("a-story");
        Json.Write(
            Steps(["en"], [new StepEntry(1, "act", new Dictionary<string, LineEntry> { ["no language"] = new(null, ["Hello."]) })]),
            folder,
            StepsFile.FileName);

        var refused = Assert.Throws<RenderException>(() => StepsReader.Read(folder));

        Assert.Contains("'no language'", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a language in another spelling is still a language, and is read in its canonical form.</summary>
    [Fact]
    public void A_steps_file_in_languages_that_are_codes_is_read()
    {
        var folder = _root.Folder("a-story");
        Json.Write(Steps(["en", "pt_br"], []), folder, StepsFile.FileName);

        var steps = StepsReader.Read(folder);

        Assert.Equal(["en", "pt-BR"], steps.Languages);
    }

    /// <summary>
    /// Why: <c>cueline render --variant</c> asks whether there is a recording before it cuts; a steps.json in
    /// a language that is not a code is said there as a mistake in the file, not as an ArgumentException.
    /// </summary>
    [Fact]
    public void Asking_for_a_recording_refuses_a_steps_file_in_a_language_that_is_not_a_code()
    {
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), "{}");
        var config = ProjectConfig.Load(_root);
        var workspace = new Workspace(_root, config, ProjectPaths.For(_root, config), null, null);
        Json.Write(Steps(["xx_?"], []), workspace.ArtifactsFor("a-story"), StepsFile.FileName);

        var refused = Assert.Throws<RenderException>(() => Cut.HasRecording(workspace, "a-story", null));

        Assert.Contains("'xx_?'", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: a steps.json written by a third-party writer that leaves out "steps" must be refused where it is
    /// read, naming the file — not end in a NullReferenceException reported as a bug in Cueline.
    /// </summary>
    [Fact]
    public void A_steps_file_with_no_steps_is_refused_where_it_is_read()
    {
        var folder = _root.Folder("a-story");
        Json.Write(Steps(["en"], null!), folder, StepsFile.FileName);

        var refused = Assert.Throws<RenderException>(() => StepsReader.Read(folder));

        Assert.Contains("steps.json of 'a-story'", refused.Message, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(folder, StepsFile.FileName), refused.Message, StringComparison.Ordinal);
        Assert.Contains("has no \"steps\"", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: <c>"steps": null</c> is the same mistake as no "steps" at all, and is said the same way.</summary>
    [Fact]
    public void A_steps_file_with_null_steps_is_refused_where_it_is_read()
    {
        var folder = _root.Folder("a-story");
        File.WriteAllText(
            Path.Combine(folder, StepsFile.FileName),
            $$"""{ "cueline": "{{Json.FormatVersion}}", "slug": "a-story", "languages": ["en"], "titles": {}, "steps": null }""");

        var refused = Assert.Throws<RenderException>(() => StepsReader.Read(folder));

        Assert.Contains("has no \"steps\"", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: <c>cueline render --variant</c> reads steps.json on its own path, through the same check; a file
    /// with no "steps" is said there as a mistake in the file too.
    /// </summary>
    [Fact]
    public void Asking_for_a_recording_refuses_a_steps_file_with_no_steps()
    {
        File.WriteAllText(Path.Combine(_root, ProjectConfig.FileName), "{}");
        var config = ProjectConfig.Load(_root);
        var workspace = new Workspace(_root, config, ProjectPaths.For(_root, config), null, null);
        Json.Write(Steps(["en"], null!), workspace.ArtifactsFor("a-story"), StepsFile.FileName);

        var refused = Assert.Throws<RenderException>(() => Cut.HasRecording(workspace, "a-story", null));

        Assert.Contains("has no \"steps\"", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: Json.Read lets a steps.json with no "steps" through, with its languages still in canonical form,
    /// so the reader that makes the film can name the mistake.
    /// </summary>
    [Fact]
    public void Reading_a_steps_file_with_no_steps_does_not_fail_on_its_languages()
    {
        var folder = _root.Folder("a-story");
        Json.Write(Steps(["pt_br"], null!), folder, StepsFile.FileName);

        var read = Json.Read<StepsDocument>(Path.Combine(folder, StepsFile.FileName));

        Assert.Null(read.Steps);
        Assert.Equal(["pt-BR"], read.Languages);
    }

    private static StepsDocument Steps(IReadOnlyList<string> languages, IReadOnlyList<StepEntry> steps)
        => new(Json.FormatVersion, "a-story", 0, 0, false, languages, new Dictionary<string, string>(), steps);
}

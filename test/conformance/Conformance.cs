using Cueline.Artifacts;

using Xunit;
using Xunit.Sdk;

namespace Cueline.Conformance;

/// <summary>
/// The check every implementation of Cueline answers to, from both ends.
/// <para>
/// An SDK is held to the story side: the same story has to read into the same <c>steps.json</c>,
/// byte for byte. The renderer is held to the other: the same frozen run has to cut into the same
/// plan, the same subtitles and the same written page. The timeline is input only — it is measured
/// from a real browser, and no two runs measure it the same.
/// </para>
/// <para>
/// When a change is meant, <c>CUELINE_ACCEPT=1</c> rewrites the patterns instead of comparing them,
/// and the change is reviewed where it belongs: in the diff.
/// </para>
/// </summary>
[Trait("Category", "Conformance")]
public sealed class Conformance
{
    /// <summary>The frozen cases, one test each.</summary>
    public static TheoryData<string> Cases() => [.. Case.Frozen()];

    /// <summary>
    /// Why: a story with no case pins nothing down; every story of the Atlas example has its frozen case.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_story_has_a_frozen_case()
    {
        var missing = Case.Stories().Select(Case.FolderFor).Except(Case.Frozen()).ToList();

        Assert.True(
            missing.Count == 0,
            "A story with no case pins nothing down. Render it and freeze it — see test/conformance/README.md. " +
            $"Missing: {string.Join(", ", missing)}");
    }

    /// <summary>
    /// Why: a case whose story is gone checks the renderer against something nobody can play any more.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Every_frozen_case_has_its_story()
    {
        var orphans = Case.Frozen().Except(Case.Stories().Select(Case.FolderFor)).ToList();

        Assert.True(
            orphans.Count == 0,
            "A case whose story is gone checks the renderer against something nobody can play any more. " +
            $"Orphans: {string.Join(", ", orphans)}");
    }

    /// <summary>
    /// Why: an SDK is held to the story side — the same story reads into the same steps.json, byte for byte.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void The_story_reads_into_the_same_steps(string name)
    {
        var story = Case.Stories().Single(s => Case.FolderFor(s) == name);

        Match(Path.Combine(Sandbox.Cases, name), StepsFile.FileName, StepsFile.ToJson(story));
    }

    /// <summary>
    /// Why: the renderer is held to the other side — the same frozen run cuts into the same plan, subtitles
    /// and written page, in every language.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void The_frozen_run_cuts_into_the_same_film(string name)
    {
        var folder = Path.Combine(Sandbox.Cases, name);

        // Every file is compared before anything fails, so one run says everything that changed.
        Assert.Multiple([.. Case.Cut(folder).Select(file => (Action)(() => Match(folder, file.Key, file.Value)))]);
    }

    private static void Match(string folder, string relative, string actual)
    {
        var path = Path.Combine(folder, relative);
        var shown = Path.Combine(Path.GetFileName(folder), relative).Replace('\\', '/');

        if (Case.Accepting)
        {
            Case.Write(path, actual);
            return;
        }

        if (!File.Exists(path))
            Assert.Fail($"{shown} is missing. Run with {Case.AcceptVariable}=1 to write it, then read the diff.");

        var expected = File.ReadAllText(path);

        if (actual == expected)
            return;

        // xUnit's own comparison says where the two part; the sentence around it says what to do.
        try
        {
            Assert.Equal(expected, actual);
        }
        catch (XunitException difference)
        {
            Assert.Fail(
                $"{shown} is not what this code makes. If the change is meant, run with " +
                $"{Case.AcceptVariable}=1 and review the diff; if not, this is the regression." +
                Environment.NewLine + difference.Message);
        }
    }
}

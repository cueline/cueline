using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// What a run clears before it plays and writes when it fails or stops — only on a run the command
/// line asked for, in the story's folder or its language's.
/// </summary>
[Collection(RunVariablesCollection.Name)]
public sealed class RunFilesTests : IDisposable
{
    private const string Slug = "a-story";

    private readonly TempFolder _from = new();

    public RunFilesTests() => Directory.CreateDirectory(_from);

    private string Story => ProjectRoot.ArtifactsFor(Slug, _from);

    public void Dispose() => _from.Dispose();

    [Fact]
    public void A_plain_test_run_has_no_failure_folder_and_writes_no_failure()
    {
        using var _ = RunVariables.Plain();

        Assert.Null(RunFiles.FailureFolderFor(Slug, _from));

        RunFiles.WriteFailure(new InvalidOperationException("broken"), screenshot: null, Slug, _from);

        Assert.False(Directory.Exists(Story));
    }

    [Fact]
    public void A_filmed_run_writes_its_failure_into_its_languages_folder()
    {
        using var _ = RunVariables.Record("pl");

        var folder = RunFiles.FailureFolderFor(Slug, _from);

        Assert.Equal(Path.Combine(Story, "pl"), folder);

        RunFiles.WriteFailure(new InvalidOperationException("broken"), FailureFile.ScreenshotFileName, Slug, _from);

        var failure = FailureFile.TryRead(folder!);

        Assert.NotNull(failure);
        Assert.Equal("record", failure.Run);
        Assert.Equal("pl", failure.Language);
        Assert.Equal("broken", failure.Message);
        Assert.Equal(FailureFile.ScreenshotFileName, failure.Screenshot);
    }

    [Fact]
    public void Names_the_kind_of_run_that_failed()
    {
        using (RunVariables.Measure())
        {
            RunFiles.WriteFailure(new InvalidOperationException("broken"), screenshot: null, Slug, _from);
            Assert.Equal("measure", FailureFile.TryRead(Story)!.Run);
        }

        using (RunVariables.Frames())
        {
            RunFiles.WriteFailure(new InvalidOperationException("broken"), screenshot: null, Slug, _from);
            Assert.Equal("frames", FailureFile.TryRead(Story)!.Run);
        }
    }

    /// <summary>
    /// Why: the story's own exception is what the run is about to report. A failure that cannot be
    /// written is said on the error output, never thrown over it.
    /// </summary>
    [Fact]
    public void A_failure_that_cannot_be_written_is_never_thrown()
    {
        using var _ = RunVariables.Record();

        // A file where the folder should be.
        Directory.CreateDirectory(Path.GetDirectoryName(Story)!);
        File.WriteAllText(Story, "in the way");

        RunFiles.WriteFailure(new InvalidOperationException("broken"), screenshot: null, Slug, _from);
    }

    [Fact]
    public void Clears_the_failure_an_earlier_run_reported()
    {
        using var _ = RunVariables.Record();

        RunFiles.WriteFailure(new InvalidOperationException("broken"), screenshot: null, Slug, _from);
        Assert.NotNull(FailureFile.TryRead(Story));

        RunFiles.ClearFailure(Slug, _from);

        Assert.Null(FailureFile.TryRead(Story));
    }

    [Fact]
    public void A_plain_run_leaves_an_earlier_failure_alone()
    {
        using (RunVariables.Record())
            RunFiles.WriteFailure(new InvalidOperationException("broken"), screenshot: null, Slug, _from);

        using (RunVariables.Plain())
            RunFiles.ClearFailure(Slug, _from);

        Assert.NotNull(FailureFile.TryRead(Story));
    }

    [Fact]
    public void Writes_the_covered_places_only_on_a_filmed_or_photographed_run_that_asked_for_covers()
    {
        using (RunVariables.Plain())
        {
            RunFiles.WriteRedactions(3, Slug, _from);
            Assert.Null(RedactionsFile.TryRead(Story));
        }

        using (RunVariables.Record())
        {
            RunFiles.WriteRedactions(null, Slug, _from);
            Assert.Null(RedactionsFile.TryRead(Story));

            RunFiles.WriteRedactions(3, Slug, _from);
            Assert.Equal(3, RedactionsFile.TryRead(Story));
        }

        using (RunVariables.Frames())
        {
            RunFiles.WriteRedactions(5, Slug, _from);
            Assert.Equal(5, RedactionsFile.TryRead(Story));
        }
    }

    /// <summary>
    /// Why: the count of covered places and the guide's pictures are reported as this run's. Left from
    /// an earlier run, they would be reported for a run that covered or photographed nothing.
    /// </summary>
    [Fact]
    public void Clears_what_an_earlier_run_left_before_a_run_that_writes_it_again()
    {
        RedactionsFile.Write(2, Story);

        using (RunVariables.Plain())
            RunFiles.ClearBefore(Slug, _from);

        Assert.Equal(2, RedactionsFile.TryRead(Story));

        using (RunVariables.Record())
            RunFiles.ClearBefore(Slug, _from);

        Assert.Null(RedactionsFile.TryRead(Story));
    }

    [Fact]
    public void A_frames_only_run_clears_the_earlier_pictures_too()
    {
        var stills = StillsFile.PathIn(Story, StillsFile.ScreenFileFor(1));

        Directory.CreateDirectory(Path.GetDirectoryName(stills)!);
        File.WriteAllBytes(stills, [1]);

        using (RunVariables.Frames())
            RunFiles.ClearBefore(Slug, _from);

        Assert.False(File.Exists(stills));
    }
}

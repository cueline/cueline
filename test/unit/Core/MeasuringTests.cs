using Cueline.Artifacts;

namespace Cueline.Tests;

public sealed class MeasuringTests : IDisposable
{
    private readonly TempFolder folder = new();

    /// <summary>
    /// The point of measuring. The narrator starts, the action runs, and the two finish together —
    /// which is how someone giving an instruction does it. Which steps wait is <c>look.timing</c>
    /// (TimingTests); this one is told to.
    /// </summary>
    [Fact]
    public async Task Waits_before_acting_so_that_the_action_ends_with_the_sentence()
    {
        var acted = 0;

        var timeline = await Stage().PlayAsync(
            [Step.Do(() => { acted++; return Task.Delay(50); }).ActLast()],
            new PlayOptions
            {
                Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(400) },
                ActionDurations = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(50) },
            });

        var step = Assert.Single(timeline.Steps);

        Assert.Equal(1, acted);
        Assert.True(step.ActionEndMs - step.StartMs >= 350, $"the action ended after {step.ActionEndMs - step.StartMs} ms");
        Assert.True(step.EndMs - step.StartMs < 900, $"the step lasted {step.EndMs - step.StartMs} ms");
    }

    /// <summary>
    /// A fleeting step is looking for something that will not still be there. Waiting first and
    /// looking afterwards finds nothing.
    /// </summary>
    [Fact]
    public async Task Never_waits_before_a_fleeting_step()
    {
        var timeline = await Stage().PlayAsync(
            [Step.Do(Nothing).Fleeting()],
            new PlayOptions
            {
                Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(400) },
                ActionDurations = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(10) },
            });

        var step = Assert.Single(timeline.Steps);

        Assert.True(step.ActionEndMs - step.StartMs < 200, $"it waited {step.ActionEndMs - step.StartMs} ms");
    }

    [Fact]
    public async Task Acts_at_once_when_nothing_has_been_measured()
    {
        var timeline = await Stage().PlayAsync(
            [Step.Do(Nothing)],
            new PlayOptions { Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(400) } });

        var step = Assert.Single(timeline.Steps);

        Assert.True(step.ActionEndMs - step.StartMs < 200, $"it waited {step.ActionEndMs - step.StartMs} ms");
    }

    /// <summary>
    /// A plain test run of a story that was rendered before finds the narration's durations on disk,
    /// and has no narrator to wait for. It goes at its own speed, as it did before the first render.
    /// </summary>
    [Fact]
    public void A_run_that_is_not_filmed_never_waits_for_the_narration_of_an_earlier_render()
    {
        Directory.CreateDirectory(folder);

        Json.Write(
            new VoiceDocument(
                Json.FormatVersion,
                "a-story",
                new Dictionary<string, VoiceLanguage>(),
                new Dictionary<string, int> { ["1"] = 4674 }),
            folder,
            VoiceFile.FileName);

        Assert.NotNull(VoiceFile.TryReadDurations(folder));
        Assert.False(Recording.Requested, "this test assumes it is not run inside a recording");

        Assert.Null(RunFiles.OptionsFor(folder).Narration);
    }

    [Fact]
    public void Writes_what_each_action_took_and_reads_it_back()
    {
        Directory.CreateDirectory(folder);

        var timeline = new Timeline(
            [new TimelineStep(1, TimeSpan.Zero, TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(3000), []), new TimelineStep(2, TimeSpan.FromMilliseconds(3000), TimeSpan.FromMilliseconds(3400), TimeSpan.FromMilliseconds(3900), [])],
            []);

        ActionsFile.Write(timeline, "fingerprint", folder);

        var measured = ActionsFile.TryRead(folder, "fingerprint");

        Assert.NotNull(measured);
        Assert.Equal(1200, measured[1]);
        Assert.Equal(400, measured[2]);
    }

    /// <summary>
    /// Inserting one step shifts every number after it. Timings quietly off by one step are worse
    /// than no timings at all, so measurements taken from a different version are treated as absent.
    /// </summary>
    [Fact]
    public void Ignores_measurements_taken_from_a_different_story()
    {
        Directory.CreateDirectory(folder);

        ActionsFile.Write(new Timeline([new TimelineStep(1, TimeSpan.Zero, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200), [])], []), "before", folder);

        Assert.Null(ActionsFile.TryRead(folder, "after"));
    }

    [Fact]
    public void Has_nothing_to_read_before_anything_has_been_measured()
    {
        Directory.CreateDirectory(folder);

        Assert.Null(ActionsFile.TryRead(folder, "anything"));
    }

    /// <summary>The fingerprint is of the read story, so any change to it changes the fingerprint.</summary>
    [Fact]
    public void Fingerprints_the_story_it_measured()
    {
        Directory.CreateDirectory(folder);

        Assert.Equal(string.Empty, ActionsFile.Fingerprint(folder));

        File.WriteAllText(Path.Combine(folder, StepsFile.FileName), "{}");
        var first = ActionsFile.Fingerprint(folder);

        File.WriteAllText(Path.Combine(folder, StepsFile.FileName), "{ }");
        var second = ActionsFile.Fingerprint(folder);

        Assert.NotEmpty(first);
        Assert.NotEqual(first, second);
    }

    private static Task Nothing() => Task.CompletedTask;

    private static PagelessStage Stage() => new();

    public void Dispose() => folder.Dispose();
}

using Cueline.Artifacts;

namespace Cueline.Tests;

public sealed class PlaybackTests
{
    [Fact]
    public async Task Numbers_steps_by_position_and_leaves_off_camera_work_out_of_it()
    {
        var timeline = await Stage().PlayAsync(
        [
            Step.Do(Nothing),
            Step.OffCamera(Nothing),
            Step.Still(),
        ]);

        Assert.Equal([1, 2], timeline.Steps.Select(s => s.Number));
    }

    /// <summary>
    /// A skipped step keeps its number, so every sentence after it stays on the action it belongs
    /// to — but it gets no span, which is what tells the renderer not to play its narration over
    /// something that never happened.
    /// </summary>
    [Fact]
    public async Task Keeps_the_number_of_a_step_it_skips_but_gives_it_no_place_in_the_film()
    {
        var timeline = await Stage().PlayAsync(
        [
            Step.Do(Nothing),
            Step.Do(Nothing).When(() => false),
            Step.Do(Nothing),
        ]);

        Assert.Equal([1, 3], timeline.Steps.Select(s => s.Number));
    }

    [Fact]
    public async Task Runs_a_step_whose_condition_holds()
    {
        var timeline = await Stage().PlayAsync([Step.Do(Nothing).When(() => true)]);

        Assert.Single(timeline.Steps);
    }

    [Fact]
    public async Task Marks_off_camera_work_as_a_span_to_cut()
    {
        var timeline = await Stage().PlayAsync(
        [
            Step.Do(Nothing),
            Step.OffCamera(() => Task.Delay(120)),
        ]);

        var cut = Assert.Single(timeline.Cuts);

        Assert.True(cut.ToMs - cut.FromMs >= 120 - Slack, $"the cut lasted {cut.ToMs - cut.FromMs} ms");
    }

    /// <summary>
    /// The moment the action finished is recorded apart from the end of the step, because it is the
    /// only one at which the screen is settled on what the step did.
    /// </summary>
    [Fact]
    public async Task Notes_when_the_action_finished_apart_from_when_the_step_ends()
    {
        var timeline = await Stage().PlayAsync(
            [Step.Do(() => Task.Delay(120))],
            new PlayOptions { Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(600) } });

        var step = Assert.Single(timeline.Steps);

        Assert.True(step.ActionEndMs < step.EndMs, "the action should finish before the sentence does");
        Assert.True(step.ActionEndMs - step.StartMs >= 120 - Slack, $"the action took {step.ActionEndMs - step.StartMs} ms");
    }

    /// <summary>
    /// The whole reason speech is synthesised first: a step that finishes early waits on screen
    /// until its sentence is over.
    /// </summary>
    [Fact]
    public async Task Holds_a_finished_step_until_its_sentence_ends()
    {
        var timeline = await Stage().PlayAsync(
            [Step.Do(Nothing)],
            new PlayOptions { Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(250) } });

        var step = Assert.Single(timeline.Steps);
        var lasted = step.EndMs - step.StartMs;

        // Wall clock: Task.Delay may return early and the clock truncates, hence Slack.
        Assert.True(lasted >= 250 - Slack, $"the step lasted {lasted} ms");
    }

    /// <summary>A narrator already behind does not get the film to stop and wait for them.</summary>
    [Fact]
    public async Task Does_not_stall_for_a_sentence_the_action_already_outlasted()
    {
        var timeline = await Stage().PlayAsync(
            [Step.Do(() => Task.Delay(200))],
            new PlayOptions { Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(10) } });

        var step = Assert.Single(timeline.Steps);

        Assert.True(step.EndMs - step.StartMs < 1000, $"the step lasted {step.EndMs - step.StartMs} ms");
    }

    /// <summary>
    /// Recording starts when the browser context does, not when the first step runs. Everything
    /// before that first step is already in the file, and the timeline has to be measured from the
    /// same zero the renderer will cut from.
    /// </summary>
    [Fact]
    public async Task Counts_from_the_first_frame_of_the_video_not_the_first_step()
    {
        var timeline = await Stage().PlayAsync(
            [Step.Do(Nothing)],
            new PlayOptions { RecordingStartedAt = DateTimeOffset.UtcNow.AddSeconds(-5) });

        Assert.True(timeline.Steps[0].StartMs >= 5000 - Slack, $"the step started at {timeline.Steps[0].StartMs} ms");
    }

    [Fact]
    public async Task Never_touches_the_page()
    {
        // Stage() hands back a page that throws on sight. Playing a story must not reach for it:
        // everything to do with the browser lives in the actions, which belong to the caller.
        var timeline = await Stage().PlayAsync([Step.Do(Nothing), Step.Still()]);

        Assert.Equal(2, timeline.Steps.Count);
    }

    [Fact]
    public void Writes_the_timeline_as_the_renderer_expects_it()
    {
        var json = TimelineFile.ToJson(
            new Timeline(
                [new TimelineStep(1, TimeSpan.Zero, TimeSpan.FromMilliseconds(900), TimeSpan.FromMilliseconds(1200), [new Mark(40, 60, 120, 32)]), new TimelineStep(2, TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(2600), TimeSpan.FromMilliseconds(3000), [])],
                [new TimelineCut(TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(1500))]),
            [new Take(0, "take-0.webm", TimeSpan.Zero, TimeSpan.FromMilliseconds(3400))]);

        Assert.Equal(
            """
            {
              "cueline": "0.1",
              "takes": [
                {
                  "n": 0,
                  "video": "take-0.webm",
                  "closedAtMs": 3400,
                  "steps": [
                    {
                      "n": 1,
                      "startMs": 0,
                      "actionEndMs": 900,
                      "endMs": 1200,
                      "marks": [
                        {
                          "x": 40,
                          "y": 60,
                          "w": 120,
                          "h": 32
                        }
                      ]
                    },
                    {
                      "n": 2,
                      "startMs": 1500,
                      "actionEndMs": 2600,
                      "endMs": 3000
                    }
                  ],
                  "cuts": [
                    {
                      "fromMs": 1200,
                      "toMs": 1500
                    }
                  ]
                }
              ]
            }
            """.ReplaceLineEndings("\n"),
            json);
    }

    // --- material ------------------------------------------------------------------------------

    /// <summary>
    /// What a wall-clock measurement is allowed to be out by. Timers fire a fraction early, the
    /// clock truncates downwards, and a loaded build machine does neither favour.
    /// </summary>
    private const int Slack = 20;

    /// <summary>
    /// A held step goes on after everything else it was waiting for. The words running out is not
    /// the same as the screen being finished: a list that slides in outlasts the sentence about it.
    /// </summary>
    [Fact]
    public async Task Holds_a_step_on_screen_for_as_long_as_it_asked()
    {
        var timeline = await Stage().PlayAsync([Step.Do(Nothing).Hold(TimeSpan.FromMilliseconds(200))]);

        var step = Assert.Single(timeline.Steps);

        Assert.True(
            step.EndMs - step.ActionEndMs >= 200 - Slack,
            $"the step lasted {step.EndMs - step.ActionEndMs} ms after its action");
    }

    /// <summary>
    /// Added to the wait for the narrator rather than replacing it. A step that both says something
    /// and holds must do both, or the hold silently shortens the film wherever the sentence was
    /// longer.
    /// </summary>
    [Fact]
    public async Task Holds_on_top_of_the_sentence_rather_than_instead_of_it()
    {
        var timeline = await Stage().PlayAsync(
            [Step.Do(Nothing).Hold(TimeSpan.FromMilliseconds(200))],
            new PlayOptions { Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(300) } });

        var step = Assert.Single(timeline.Steps);

        Assert.True(
            step.EndMs - step.StartMs >= 500 - Slack,
            $"the step lasted {step.EndMs - step.StartMs} ms in all");
    }

    /// <summary>The still picture is taken where it always was, which a hold must not move.</summary>
    [Fact]
    public async Task Leaves_the_moment_the_action_finished_where_it_was()
    {
        var timeline = await Stage().PlayAsync([Step.Do(Nothing).Hold(TimeSpan.FromMilliseconds(400))]);

        var step = Assert.Single(timeline.Steps);

        Assert.True(
            step.ActionEndMs - step.StartMs < 200,
            $"the action was recorded as finishing {step.ActionEndMs - step.StartMs} ms in");
    }

    [Fact]
    public void Refuses_to_hold_off_camera_work()
        => Assert.Throws<InvalidOperationException>(() => Step.OffCamera(Nothing).Hold(TimeSpan.FromMilliseconds(200)));

    [Fact]
    public void Refuses_to_hold_for_less_than_no_time()
        => Assert.Throws<ArgumentOutOfRangeException>(() => Step.Do(Nothing).Hold(TimeSpan.FromMilliseconds(-1)));

    private static Task Nothing() => Task.CompletedTask;

    /// <summary>A stage with no browser behind it. See <see cref="PagelessStage"/>.</summary>
    private static PagelessStage Stage() => new();
}

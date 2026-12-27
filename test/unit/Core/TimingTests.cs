using System.Diagnostics;

namespace Cueline.Tests;

/// <summary>
/// Where a step's action falls in its sentence once a render has measured both (<c>look.timing</c>).
/// <para>
/// Every step here has a sentence of 600 ms and an action measured at 0 ms, so a step that waits
/// waits about 600 ms and one that does not acts within a few dozen. The bounds are wide on purpose:
/// what is tested is which side of the sentence the action is on, not the scheduler.
/// </para>
/// </summary>
public sealed class TimingTests
{
    private const int SentenceMs = 600;

    private const int Waited = 450;

    private const int AtOnce = 250;

    /// <summary>
    /// Why: a board turning to its next scene, a reveal, a page shown — the sentence is about what the
    /// step brings on screen, so the step acts as the sentence starts. Waiting first had every board
    /// film narrate each picture before it appeared by about 11 s on average.
    /// </summary>
    [Fact]
    public async Task A_step_that_never_reaches_for_the_pointer_shows_as_its_sentence_starts()
    {
        var shown = await TimeAsync(stage => Step.Do(() => Task.CompletedTask), mark: "shown");

        Assert.True(shown["shown"] < AtOnce, $"shown after {shown["shown"]} ms");
    }

    /// <summary>
    /// Why: "click Add above the list" is said first and done as the sentence ends, the way a person
    /// explaining it does it. A click at the start of the sentence is a recording of a machine.
    /// </summary>
    [Fact]
    public async Task A_click_lands_as_its_sentence_ends()
    {
        var at = await TimeAsync(stage => Step.Do(() => ClickAsync(stage)));

        Assert.True(at["click"] >= Waited, $"clicked after {at["click"]} ms");
    }

    /// <summary>
    /// Why: a step that opens a panel and then clicks in it shows the panel with its sentence and
    /// clicks as the sentence ends — the wait is spent at the pointer, not before the step.
    /// </summary>
    [Fact]
    public async Task What_a_step_shows_before_its_click_is_on_screen_as_the_sentence_starts()
    {
        var at = await TimeAsync(
            stage => Step.Do(async () =>
            {
                Mark("shown");
                await ClickAsync(stage);
            }),
            mark: null);

        Assert.True(at["shown"] < AtOnce, $"shown after {at["shown"]} ms");
        Assert.True(at["click"] >= Waited, $"clicked after {at["click"]} ms");
    }

    /// <summary>
    /// Why: the wait is owed once per step. A second click in the same step follows the first at
    /// its own pace; waiting again would make the step twice as long as its sentence.
    /// </summary>
    [Fact]
    [Trait("Category", "LocalOnly")]
    public async Task Only_the_first_click_of_a_step_waits()
    {
        var watch = Stopwatch.StartNew();

        await TimeAsync(stage => Step.Do(async () =>
        {
            await ClickAsync(stage);
            await ClickAsync(stage);
        }));

        Assert.True(watch.ElapsedMilliseconds < SentenceMs + 600, $"the step took {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>Why: a single step can be timed against the project's setting without changing it.</summary>
    [Fact]
    public async Task A_step_can_act_first_or_last_whatever_it_does()
    {
        var first = await TimeAsync(stage => Step.Do(() => ClickAsync(stage)).ActFirst());
        var last = await TimeAsync(stage => Step.Do(() => Task.CompletedTask).ActLast(), mark: "shown");

        Assert.True(first["click"] < AtOnce, $"ActFirst clicked after {first["click"]} ms");
        Assert.True(last["shown"] >= Waited, $"ActLast acted after {last["shown"]} ms");
    }

    /// <summary>Why: a whole line (a board series, say) can be timed one way in cueline.json.</summary>
    [Fact]
    public async Task The_project_setting_times_every_step_that_does_not_say()
    {
        var shown = await TimeAsync(stage => Step.Do(() => ClickAsync(stage)), timing: ActionTiming.ShowFirst);
        var last = await TimeAsync(stage => Step.Do(() => Task.CompletedTask), timing: ActionTiming.ActLast, mark: "shown");

        Assert.True(shown["click"] < AtOnce, $"show-first clicked after {shown["click"]} ms");
        Assert.True(last["shown"] >= Waited, $"act-last acted after {last["shown"]} ms");
    }

    /// <summary>Why: a fleeting step looks for something that will not be there for long; nothing delays it.</summary>
    [Fact]
    public async Task A_fleeting_click_never_waits()
    {
        var at = await TimeAsync(stage => Step.Do(() => ClickAsync(stage)).Fleeting());

        Assert.True(at["click"] < AtOnce, $"clicked after {at["click"]} ms");
    }

    [Theory]
    [InlineData(null, ActionTiming.Auto)]
    [InlineData("auto", ActionTiming.Auto)]
    [InlineData("Show-First", ActionTiming.ShowFirst)]
    [InlineData("act-last", ActionTiming.ActLast)]
    public void The_setting_reads_by_name(string? name, ActionTiming expected) =>
        Assert.Equal(expected, ActionTimings.Parse(name));

    [Fact]
    public void An_unknown_timing_stops_the_run() =>
        Assert.Throws<CuelineException>(() => ActionTimings.Parse("late"));

    // --- harness

    private static readonly AsyncLocal<Dictionary<string, long>?> Marks = new();

    private static readonly AsyncLocal<Stopwatch?> Watch = new();

    private static void Mark(string name)
    {
        if (Marks.Value is { } marks && Watch.Value is { } watch)
            marks.TryAdd(name, watch.ElapsedMilliseconds);
    }

    private static Task ClickAsync(IPlaywrightStage stage) => stage.Camera.ClickAsync(new Target());

    /// <summary>
    /// Plays one measured step and returns when, from the start of the step, each named moment came:
    /// "click" for the first pointer click, and <paramref name="mark"/> once the action returns.
    /// </summary>
    private static async Task<Dictionary<string, long>> TimeAsync(
        Func<IPlaywrightStage, Step> make,
        ActionTiming timing = ActionTiming.Auto,
        string? mark = null)
    {
        var stage = new PagelessStage();
        var marks = new Dictionary<string, long>();
        var watch = new Stopwatch();

        Marks.Value = marks;
        Watch.Value = watch;

        var step = make(stage);
        var timed = Step.Do(async () =>
        {
            await step.Action();

            if (mark is not null)
                Mark(mark);
        });

        // The flags of the step under test, on the step that is played.
        if (!step.HoldsBeforeActing)
            timed.Fleeting();

        if (step.Timing == ActionTiming.ShowFirst)
            timed.ActFirst();
        else if (step.Timing == ActionTiming.ActLast)
            timed.ActLast();

        // The step starts at once on a stage with no page, so the step's start is the watch's zero.
        watch.Start();

        await stage.PlayAsync(
            [timed],
            new PlayOptions
            {
                Narration = new Dictionary<int, TimeSpan> { [1] = TimeSpan.FromMilliseconds(SentenceMs) },
                ActionDurations = new Dictionary<int, TimeSpan> { [1] = TimeSpan.Zero },
                Timing = timing,
            });

        return marks;
    }

    private sealed class Target : ICameraTarget
    {
        public Task ReadyForClickAsync(IScene scene, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<TargetBox> FrameAsync(IScene scene, CancellationToken cancellationToken = default) => Task.FromResult(new TargetBox(0, 0, 10, 10));

        public Task LightAsync(IScene scene, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task MovePointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ClickPointerAsync(IScene scene, double x, double y, CancellationToken cancellationToken = default)
        {
            Mark("click");
            return Task.CompletedTask;
        }

        public Task ClearAsync(IScene scene, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task TypeAsync(IScene scene, string text, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

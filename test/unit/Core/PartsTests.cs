namespace Cueline.Tests;

/// <summary>
/// Parts of one story played inside another, off camera, to put the application into the state the
/// film is about. Everything here is about what the viewer ends up with — a part is not a new kind
/// of step, it is off-camera work that happens to be written elsewhere.
/// </summary>
public sealed class PartsTests
{
    [Fact]
    public async Task Plays_every_part_in_the_order_they_were_handed_over()
    {
        var done = new List<string>();

        await Stage().PlayAsync(
        [
            Step.OffCamera(Part(done, "sign in", "pick a plan"), Part(done, "new company")),
            Step.Do(() => Note(done, "the film")),
        ]);

        Assert.Equal(["sign in", "pick a plan", "new company", "the film"], done);
    }

    /// <summary>
    /// One cut, not one per step and not one per part. It is one stretch the viewer never sees, and
    /// a renderer handed a dozen adjacent cuts would do a dozen times the arithmetic to arrive at
    /// the same film.
    /// </summary>
    [Fact]
    public async Task Leaves_one_span_to_cut_however_many_parts_it_was_given()
    {
        var done = new List<string>();

        var timeline = await Stage().PlayAsync(
        [
            Step.OffCamera(Part(done, "a", "b", "c"), Part(done, "d", "e")),
            Step.Do(Nothing),
        ]);

        Assert.Single(timeline.Cuts);
    }

    /// <summary>
    /// The narration inside a part is never said when the part is played off camera, and this is why
    /// it cannot be: the whole run of them takes no step number, and narration is keyed by number.
    /// There is nowhere for a sentence to land, so none can land on the wrong action.
    /// </summary>
    [Fact]
    public async Task Takes_no_step_numbers_from_the_story_it_is_spliced_into()
    {
        var timeline = await Stage().PlayAsync(
        [
            Step.OffCamera(
            [
                Step.Do(Nothing).Cue("en", "Something said in the part's own film."),
                Step.Do(Nothing),
            ]),
            Step.Do(Nothing),
            Step.Do(Nothing),
        ]);

        Assert.Equal([1, 2], timeline.Steps.Select(s => s.Number));
    }

    /// <summary>
    /// A part is written for its own film, where some steps are conditional — signing in only when
    /// nobody signed in already. Ignoring that here would play the part differently depending on
    /// which film it was spliced into.
    /// </summary>
    [Fact]
    public async Task Skips_a_step_inside_a_part_that_its_condition_switched_off()
    {
        var done = new List<string>();

        await Stage().PlayAsync(
        [
            Step.OffCamera(
            [
                Step.Do(() => Note(done, "sign in")).When(() => false),
                Step.Do(() => Note(done, "open the list")),
            ]),
        ]);

        Assert.Equal(["open the list"], done);
    }

    /// <summary>
    /// The whole reason the tempo can be switched at all. Off-camera work is removed from the film,
    /// so a cursor gliding to each button and a beat after every step buy nothing and cost real
    /// seconds — several hundred milliseconds a step, dozens of steps deep into a sign-up.
    /// </summary>
    [Fact]
    public async Task Hurries_while_it_plays()
    {
        var stage = new PagelessStage();
        var during = new List<bool>();

        await stage.PlayAsync(
        [
            Step.OffCamera([Step.Do(() => Note(during, stage.Hurrying))]),
            Step.Do(() => Note(during, stage.Hurrying)),
        ]);

        Assert.Equal([true, false], during);
    }

    [Fact]
    public async Task Hands_the_tempo_back_once_the_part_is_over()
    {
        var stage = new PagelessStage();

        await stage.PlayAsync([Step.OffCamera([Step.Do(Nothing)])]);

        Assert.False(stage.Hurrying);
        Assert.Equal(1, stage.Hurries);
    }

    /// <summary>
    /// A part played off camera inside another part is the same stretch, not a second one, and it
    /// must not hand the tempo back while the outer part is still running.
    /// </summary>
    [Fact]
    public async Task Stays_hurried_through_a_part_nested_inside_a_part()
    {
        var stage = new PagelessStage();
        var during = new List<bool>();

        await stage.PlayAsync(
        [
            Step.OffCamera(
            [
                Step.OffCamera([Step.Do(Nothing)]),
                Step.Do(() => Note(during, stage.Hurrying)),
            ]),
        ]);

        Assert.Equal([true], during);
        Assert.False(stage.Hurrying);
    }

    /// <summary>
    /// Read while the story is read, not while it is recorded. A part built lazily would be
    /// enumerated in the middle of a take, which is the most expensive moment for it to be wrong.
    /// </summary>
    [Fact]
    public void Reads_the_parts_it_is_given_before_anything_is_played()
    {
        var read = false;

        Step.OffCamera(Counted(() => read = true));

        Assert.True(read);
    }

    [Fact]
    public void Says_which_part_was_missing()
    {
        var thrown = Assert.Throws<ArgumentException>(
            () => Step.OffCamera([Step.Do(Nothing)], null!));

        Assert.Contains("Part 2 of 2", thrown.Message);
    }

    /// <summary>
    /// A close-up is framed on the boxes a step wrote down while it ran. Boxes written down by
    /// setting-up belong to no step in this film, and left in place they are picked up by the first
    /// step that is filmed — which showed up in a desktop example as a still opening shot
    /// closing in on a key nobody had pressed on camera.
    /// </summary>
    [Fact]
    public async Task Leaves_behind_none_of_the_boxes_the_setting_up_touched()
    {
        var stage = new PagelessStage();

        var timeline = await stage.PlayAsync(
        [
            Step.OffCamera([Step.Do(() => Touch(stage, 10)), Step.Do(() => Touch(stage, 20))]),
            Step.Do(Nothing),
        ]);

        Assert.Empty(Assert.Single(timeline.Steps).Marks);
    }

    /// <summary>What a filmed step does keep, so the test above is about the cut and nothing else.</summary>
    [Fact]
    public async Task Keeps_the_boxes_a_filmed_step_touched()
    {
        var stage = new PagelessStage();

        var timeline = await stage.PlayAsync([Step.Do(() => Touch(stage, 10))]);

        Assert.Single(Assert.Single(timeline.Steps).Marks);
    }

    private static Task Touch(PagelessStage stage, int at)
    {
        stage.Marks.Note(at, at, 40, 20);

        return Task.CompletedTask;
    }

    private static IEnumerable<Step> Part(List<string> done, params string[] names)
        => names.Select(name => Step.Do(() => Note(done, name)));

    private static IEnumerable<Step> Counted(Action read)
    {
        read();

        yield return Step.Do(Nothing);
    }

    private static Task Note<T>(List<T> done, T what)
    {
        done.Add(what);

        return Task.CompletedTask;
    }

    private static Task Nothing() => Task.CompletedTask;

    private static PagelessStage Stage() => new();
}

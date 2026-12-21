using Cueline.Render;

namespace Cueline.Tests;

/// <summary>
/// The rule that tells motion that jerks from motion that runs, and from a picture standing still.
/// The frames are made up — for each one, how much it changed — so the rule can be argued without a film.
/// </summary>
public sealed class SmoothnessCheckTests
{
    private const int Fps = 30;

    /// <summary>
    /// Why: the films stuttered because a take recorded at 25 frames a second was cut to 30, which
    /// repeats every sixth frame while a dot travels a diagram. That beat is what the check exists for.
    /// </summary>
    [Fact]
    public void Finds_every_sixth_frame_repeated_while_something_moves()
    {
        var moved = Pattern(Fps * 4, i => i % 6 != 5);

        var stutter = Assert.Single(SmoothnessCheck.Stutters(moved, Fps));

        Assert.Equal(6, stutter.Every);
        Assert.True(stutter.Repeats >= 18);
        Assert.Empty(SmoothnessCheck.Freezes(moved, Fps));
    }

    /// <summary>
    /// Why: a film recorded at its own rate has nothing repeated; motion that runs is clean.
    /// </summary>
    [Fact]
    public void Leaves_motion_that_runs_alone()
    {
        var moved = Pattern(Fps * 4, _ => true);

        Assert.Empty(SmoothnessCheck.Stutters(moved, Fps));
        Assert.Empty(SmoothnessCheck.Freezes(moved, Fps));
    }

    /// <summary>
    /// Why: a board that is only read has no motion in it, and must never be reported — not as a
    /// beat, not as a freeze. Nor the moment a slide comes in and then rests on it.
    /// </summary>
    [Fact]
    public void Leaves_a_still_picture_alone()
    {
        var still = Pattern(Fps * 5, _ => false);
        var arrives = Pattern(Fps * 5, i => i < Fps);

        Assert.Empty(SmoothnessCheck.Stutters(still, Fps));
        Assert.Empty(SmoothnessCheck.Freezes(still, Fps));
        Assert.Empty(SmoothnessCheck.Stutters(arrives, Fps));
        Assert.Empty(SmoothnessCheck.Freezes(arrives, Fps));
    }

    /// <summary>
    /// Why: an animation that slows to a stop has frames that hardly change before it rests. Repeats
    /// that come further and further apart are not a beat.
    /// </summary>
    [Fact]
    public void Leaves_an_animation_that_slows_to_a_stop_alone()
    {
        var repeats = new HashSet<int> { 20, 24, 29, 35, 42, 50 };
        var moved = Pattern(Fps * 3, i => i < 55 && !repeats.Contains(i));

        Assert.Empty(SmoothnessCheck.Stutters(moved, Fps));
        Assert.Empty(SmoothnessCheck.Freezes(moved, Fps));
    }

    /// <summary>
    /// Why: a browser too busy to paint held one picture for 80 to 360 ms while everything around
    /// it moved. Anything over 120 ms in the middle of motion is a freeze; less is not.
    /// </summary>
    [Fact]
    public void Finds_a_picture_held_over_120_ms_in_the_middle_of_motion()
    {
        var stall = Pattern(Fps * 3, i => i is < 40 or >= 47);
        var blink = Pattern(Fps * 3, i => i is < 40 or >= 42);

        var freeze = Assert.Single(SmoothnessCheck.Freezes(stall, Fps));

        Assert.Equal(39, freeze.AtMs);
        Assert.Equal(267, freeze.HeldMs);
        Assert.Empty(SmoothnessCheck.Freezes(blink, Fps));
    }

    /// <summary>
    /// Why: a picture that stands still for seconds between two animations is the film resting on
    /// purpose, not a browser falling behind; and a cursor that arrives and rests, with no motion
    /// running on, is not a freeze either.
    /// </summary>
    [Fact]
    public void Leaves_a_rest_between_two_animations_alone()
    {
        var rest = Pattern(Fps * 5, i => i is < 40 or >= 40 + (2 * Fps));
        var halting = Pattern(Fps * 3, i => (i < 40 && i % 3 != 0) || i >= 46);

        Assert.Empty(SmoothnessCheck.Freezes(rest, Fps));
        Assert.Empty(SmoothnessCheck.Freezes(halting, Fps));
    }

    /// <summary>
    /// Why: a repeated frame comes back from the encoder a level or two off the one before. That is
    /// noise; three levels in any one cell is motion.
    /// </summary>
    [Fact]
    public void Counts_a_frame_as_moved_only_past_the_encoders_noise()
    {
        byte[] before = [10, 10, 10, 10];

        Assert.True(SmoothnessCheck.Change(before, [11, 9, 12, 10]) < SmoothnessCheck.MovedBy);
        Assert.True(SmoothnessCheck.Change(before, [10, 10, 13, 10]) >= SmoothnessCheck.MovedBy);
    }

    /// <summary>
    /// Why: on a real film a slow fade changes by two to four levels a frame, so every other frame
    /// falls under the noise line. Repeats are judged only between frames that clearly move — and
    /// an animation turning round, slow for a moment, is not a freeze.
    /// </summary>
    [Fact]
    public void Leaves_motion_at_the_edge_of_the_noise_alone()
    {
        var fade = Enumerable.Range(0, Fps * 3).Select(i => i == 0 ? 0 : i % 2 == 0 ? 2 : 4).ToList();
        var turning = Enumerable.Range(0, Fps * 3).Select(i => i is 40 or 41 or 42 ? 1 : i is 39 or 43 ? 4 : i == 0 ? 0 : 20).ToList();

        Assert.Empty(SmoothnessCheck.Stutters(fade, Fps));
        Assert.Empty(SmoothnessCheck.Freezes(turning, Fps));
    }

    /// <summary>
    /// Why: only what was recorded is judged. The title card, a spliced clip and the end slate are
    /// not a take, and a clip made at another rate is not the recorder's fault.
    /// </summary>
    [Fact]
    public void Looks_only_at_the_recorded_stretches()
    {
        var plan = new FilmPlan(
            [
                new FilmSegment(0, 100, 400),
                new FilmSegment(0, 3000, 5000),
                new FilmSegment(0, 0, 1500, Clip: "clip.mp4"),
                new FilmSegment(1, 200, 700),
            ],
            [],
            [],
            DurationMs: 3000 + 300 + 2000 + 1500 + 500 + 4000,
            TrailMs: 4000);

        Assert.Equal([(3000, 5300), (6800, 7300)], SmoothnessCheck.Windows(plan));
    }

    /// <summary>
    /// Why: the warning has to say where to look and what to do — a time in the film, and the cause
    /// each finding usually has.
    /// </summary>
    [Fact]
    public void Says_where_the_film_jerks_and_why()
    {
        var report = new SmoothnessReport(1000, 800, [new Stutter(326_000, 340_000, 70, 6)], [new Freeze(37_600, 233)]);

        var said = Cueline.Cli.Commands.Cut.SmoothnessProblem(report, StorySlug.Parse("meet-cueline"), Language.Parse("pl"));

        Assert.Contains("'meet-cueline' [pl]", said);
        Assert.Contains("every 6th frame at 05:26.0–05:40.0 (70 repeats)", said);
        Assert.Contains("\"encoding.fps\"", said);
        Assert.Contains("00:37.6 (233 ms)", said);
        Assert.False(report.Clean);
    }

    /// <summary>For each frame, how much it changed: plainly moving or, encoder noise aside, still.</summary>
    private static List<int> Pattern(int frames, Func<int, bool> moved)
        => [.. Enumerable.Range(0, frames).Select(i => i > 0 && moved(i) ? 20 : 1)];
}

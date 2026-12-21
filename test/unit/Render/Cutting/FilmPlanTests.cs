using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Tests;

public sealed class FilmPlanTests
{
    /// <summary>
    /// The film begins where the instruction begins. Launching and navigating are already in the
    /// recording and nobody needs to watch them.
    /// </summary>
    [Fact]
    public void Starts_at_the_first_step_not_at_the_first_frame()
    {
        var plan = Plan([Take([(1, 2000, 4000), (2, 4000, 6000)])]);

        Assert.Equal(2000, plan.Segments[0].FromMs);
        Assert.Equal(4000, plan.DurationMs);
    }

    /// <summary>Everything after the last step is the browser closing.</summary>
    [Fact]
    public void Ends_at_the_last_step()
        => Assert.Equal(6000, Plan([Take([(1, 2000, 4000), (2, 4000, 6000)])]).Segments[^1].ToMs);

    [Fact]
    public void Leaves_out_the_work_nobody_should_watch()
    {
        var plan = Plan([Take([(1, 0, 1000), (2, 61000, 62000)], cuts: [(1000, 61000)])]);

        Assert.Equal([new FilmSegment(0, 0, 1000), new FilmSegment(0, 61000, 62000)], plan.Segments);
        Assert.Equal(2000, plan.DurationMs);
    }

    /// <summary>
    /// The whole reason this is worked out as arithmetic rather than left to the cutting tool:
    /// taking a minute of waiting out of the middle moves every sentence after it by a minute.
    /// </summary>
    [Fact]
    public void Moves_what_is_said_after_a_cut_back_by_the_length_of_the_cut()
    {
        var plan = Plan(
            [Take([(1, 0, 1000), (2, 61000, 62000)], cuts: [(1000, 61000)])],
            Voice([(1, [500]), (2, [800])]));

        Assert.Equal(0, plan.Clips[0].AtMs);
        Assert.Equal(1000, plan.Clips[1].AtMs);
    }

    [Fact]
    public void Puts_paragraphs_one_after_another_with_a_breath_between()
    {
        var plan = Plan([Take([(1, 0, 5000)])], Voice([(1, [1200, 900])]));

        Assert.Equal(0, plan.Clips[0].AtMs);
        Assert.Equal(1200 + 400, plan.Clips[1].AtMs);
    }

    [Fact]
    public void Cuts_the_opening_a_story_asked_to_lose()
    {
        var plan = Plan([Take([(1, 0, 3000), (2, 3000, 5000)])], skipUntilStep: 1);

        Assert.Equal(3000, plan.Segments[0].FromMs);
        Assert.Equal(2000, plan.DurationMs);
    }

    // --- several takes -------------------------------------------------------------------------

    /// <summary>
    /// A story that changed identity partway has one file per take. Each starts at zero, and the
    /// finished film is their surviving stretches joined in order.
    /// </summary>
    [Fact]
    public void Joins_the_takes_in_order()
    {
        var plan = Plan([Take([(1, 0, 2000)]), Take([(2, 0, 3000)], take: 1)]);

        Assert.Equal([new FilmSegment(0, 0, 2000), new FilmSegment(1, 0, 3000)], plan.Segments);
        Assert.Equal(5000, plan.DurationMs);
    }

    /// <summary>
    /// Times restart at zero in every take, so a moment looked up without one would match the wrong
    /// recording. Both steps here start at zero and only the take tells them apart.
    /// </summary>
    [Fact]
    public void Places_what_is_said_in_the_take_it_belongs_to()
    {
        var plan = Plan(
            [Take([(1, 0, 2000)]), Take([(2, 0, 3000)], take: 1)],
            Voice([(1, [500]), (2, [900])]));

        Assert.Equal(0, plan.Clips[0].AtMs);
        Assert.Equal(2000, plan.Clips[1].AtMs);
    }

    /// <summary>
    /// Opening a new take takes time, and that time is in neither file — so it leaves the film
    /// without anything having to cut it out.
    /// </summary>
    [Fact]
    public void Loses_the_gap_between_takes_without_being_asked()
        => Assert.Equal(5000, Plan([Take([(1, 0, 2000)]), Take([(2, 0, 3000)], take: 1)]).DurationMs);

    [Fact]
    public void Leaves_out_a_take_with_nothing_worth_keeping()
    {
        var plan = Plan([Take([(1, 0, 3000)]), Take([(2, 0, 2000)], take: 1)], skipUntilStep: 1);

        Assert.Single(plan.Segments);
        Assert.Equal(1, plan.Segments[0].Take);
    }

    /// <summary>Every take is a separate recording, so each is pinned by its own clapperboard.</summary>
    [Fact]
    public void Corrects_each_take_against_its_own_file()
    {
        var plan = FilmPlan.Build(
            Timeline(
                Take([(1, 1000, 3000)], slateEndedAtMs: 600),
                Take([(2, 500, 2500)], take: 1, slateEndedAtMs: 100)),
            Steps(0),
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: new Dictionary<int, int> { [0] = 0, [1] = 0 });

        Assert.Equal(400, plan.Segments[0].FromMs);
        Assert.Equal(400, plan.Segments[1].FromMs);
    }

    // --- what comes before the first step --------------------------------------------------------

    /// <summary>
    /// A title card is film, and everything after it moves. Shifted here rather than by whatever
    /// puts the card there, because the plan is the one thing that knows every moment in the
    /// finished film — the sentences, the still pictures and how long it lasts.
    /// </summary>
    [Fact]
    public void Moves_the_whole_film_along_by_the_length_of_the_card()
    {
        var plan = FilmPlan.Build(
            Timeline(Take([(1, 0, 2000)])),
            Steps(0),
            Voice([(1, [900])]),
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: null,
            leadInMs: 2500);

        Assert.Equal(2500, plan.Clips[0].AtMs);
        Assert.Equal(4500, plan.DurationMs);
    }

    /// <summary>
    /// The card is not a segment. Segments are stretches of a recording, and cutting one out of
    /// a still picture would take the card with it.
    /// </summary>
    [Fact]
    public void Leaves_the_card_out_of_what_is_cut_from_the_recording()
    {
        var plan = FilmPlan.Build(
            Timeline(Take([(1, 0, 2000)])),
            Steps(0),
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: null,
            leadInMs: 2500);

        Assert.Equal([new FilmSegment(0, 0, 2000)], plan.Segments);
    }

    // --- close-ups -------------------------------------------------------------------------------

    /// <summary>
    /// Cutting to a close-up splits the stretch in two. The join between them is the cut, which is
    /// what cutting to a close-up is.
    /// </summary>
    [Fact]
    public void Splits_the_stretch_where_the_shot_changes()
    {
        var plan = Framed([(1, 0, 2000, null), (2, 2000, 4000, (900, 500, 120, 40))], closeUp: 2);

        Assert.Equal(2, plan.Segments.Count);
        Assert.Null(plan.Segments[0].Shot);
        Assert.NotNull(plan.Segments[1].Shot);
        Assert.Equal(2000, plan.Segments[1].FromMs);
    }

    /// <summary>A film whose story asks for no close-up is cut exactly as it always was.</summary>
    [Fact]
    public void Leaves_a_story_that_asks_for_nothing_in_one_piece()
    {
        var plan = Framed([(1, 0, 2000, null), (2, 2000, 4000, (900, 500, 120, 40))], closeUp: null);

        Assert.Single(plan.Segments);
        Assert.Null(plan.Segments[0].Shot);
    }

    /// <summary>
    /// A step that asked for a close-up but touched nothing — it only waited for something — has
    /// nothing to frame, so it is seen whole rather than framed on an invented box.
    /// </summary>
    [Fact]
    public void Shows_a_step_whole_when_it_asked_to_close_in_on_nothing()
    {
        var plan = Framed([(1, 0, 2000, null), (2, 2000, 4000, null)], closeUp: 2);

        Assert.Single(plan.Segments);
        Assert.Null(plan.Segments[0].Shot);
    }

    /// <summary>
    /// Split twice, the pieces still add up to what was there. Built carelessly, the second piece
    /// and every one after it kept the beginning of the stretch they came out of, so the middle was
    /// covered twice and the film came out seconds longer than the run that made it — which is
    /// exactly what happened the first time this ran on a desktop story.
    /// </summary>
    [Fact]
    public void Splits_a_stretch_twice_without_covering_anything_twice()
    {
        var plan = Framed(
            [
                (1, 0, 2000, null),
                (2, 2000, 4000, (900, 500, 120, 40)),
                (3, 4000, 6000, null),
            ],
            closeUp: 2);

        Assert.Equal(3, plan.Segments.Count);
        Assert.Equal([(0, 2000), (2000, 4000), (4000, 6000)], plan.Segments.Select(s => (s.FromMs, s.ToMs)));
        Assert.Equal(6000, plan.DurationMs);
    }

    /// <summary>
    /// Two close-ups running together are two shots, because they frame different things. The
    /// second is where the second step begins, not where the first one's frame happened to end.
    /// </summary>
    [Fact]
    public void Cuts_between_two_close_ups_at_the_step_that_changes_them()
    {
        var plan = Framed(
            [(1, 0, 2000, (200, 200, 80, 30)), (2, 2000, 4000, (1600, 900, 80, 30))],
            closeUp: 0);

        Assert.Equal(2, plan.Segments.Count);
        Assert.NotEqual(plan.Segments[0].Shot, plan.Segments[1].Shot);
        Assert.Equal(2000, plan.Segments[1].FromMs);
    }

    // --- the picture of the control ---------------------------------------------------------------

    /// <summary>
    /// A written instruction wants two pictures: the screen, so the reader knows where they are,
    /// and the control on its own, so they know what to look for.
    /// </summary>
    [Fact]
    public void Says_where_in_the_picture_the_control_is()
    {
        var control = Framed([(1, 0, 2000, (960, 540, 96, 32))], closeUp: null).Frames[0].Control;

        Assert.NotNull(control);
        Assert.InRange(control!.Value.X + (control.Value.Width / 2), 0.49, 0.55);
        Assert.InRange(control.Value.Y + (control.Value.Height / 2), 0.49, 0.55);
    }

    /// <summary>
    /// Measured against what is on screen, which inside a close-up is the close-up. Measured
    /// against the whole recording regardless, a control would come out at a fraction of its real
    /// place — the tighter the shot, the further off.
    /// </summary>
    [Fact]
    public void Measures_the_control_against_the_shot_it_is_seen_in()
    {
        var mark = (900, 500, 96, 32);

        var wide = Framed([(1, 0, 2000, mark)], closeUp: null).Frames[0].Control!.Value;
        var close = Framed([(1, 0, 2000, mark)], closeUp: 1).Frames[0].Control!.Value;

        Assert.True(
            close.Width > wide.Width * 1.5,
            $"the control fills {close.Width:P0} of a close-up and {wide.Width:P0} of the wide shot");
    }

    /// <summary>A step that touched nothing has nothing to crop to — every Still, for one.</summary>
    [Fact]
    public void Says_nothing_about_a_step_that_touched_nothing()
        => Assert.Null(Framed([(1, 0, 2000, null)], closeUp: null).Frames[0].Control);

    /// <summary>
    /// A control the size of the picture is the picture. Two copies of the same image under one
    /// paragraph help nobody and cost a render each.
    /// </summary>
    [Fact]
    public void Says_nothing_when_the_control_is_the_whole_screen()
        => Assert.Null(Framed([(1, 0, 2000, (20, 20, 1880, 1040))], closeUp: null).Frames[0].Control);

    /// <summary>
    /// A control against the edge cannot have room on both sides of it, so the crop stops at the
    /// edge. Left unclamped it would ask ffmpeg for pixels outside the frame.
    /// </summary>
    [Fact]
    public void Stays_inside_the_frame_at_the_edges()
    {
        var corner = Framed([(1, 0, 2000, (0, 0, 60, 30))], closeUp: null).Frames[0].Control!.Value;

        Assert.Equal(0, corner.X);
        Assert.Equal(0, corner.Y);

        var far = Framed([(1, 0, 2000, (1860, 1050, 60, 30))], closeUp: null).Frames[0].Control!.Value;

        Assert.True(far.X + far.Width <= 1, "the crop runs off the right of the frame");
        Assert.True(far.Y + far.Height <= 1, "the crop runs off the bottom of the frame");
    }

    // --- refusals ------------------------------------------------------------------------------

    [Fact]
    public void Says_so_when_a_run_recorded_nothing()
    {
        var error = Assert.Throws<RenderException>(() => Plan([Take([])]));

        Assert.Contains("nothing to cut", error.Message);
    }

    [Fact]
    public void Refuses_to_cut_the_whole_film_away()
    {
        var error = Assert.Throws<RenderException>(() => Plan([Take([(1, 0, 3000)])], skipUntilStep: 1));

        Assert.Contains("all of it", error.Message);
    }

    [Fact]
    public void Makes_a_silent_film_when_nothing_has_been_spoken()
        => Assert.Empty(Plan([Take([(1, 0, 3000)])]).Clips);

    /// <summary>
    /// The clock and the video file do not start together, and not by a little — Playwright's
    /// recorder begins seconds after it is asked to. Uncorrected, every still picture lands about
    /// a step early: the screen before the action, beside a sentence about its result.
    /// </summary>
    [Fact]
    public void Pulls_a_take_back_by_however_far_its_clock_ran_ahead_of_its_file()
    {
        // The card came down 600ms into the run and shows up at the very start of the file, so the
        // file began 600ms late.
        var plan = FilmPlan.Build(
            Timeline(Take([(1, 1000, 3000), (2, 3000, 5000)], slateEndedAtMs: 600)),
            Steps(0),
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: new Dictionary<int, int> { [0] = 0 });

        Assert.Equal(400, plan.Segments[0].FromMs);
        Assert.Equal(4400, plan.Segments[^1].ToMs);
    }

    /// <summary>
    /// The gap is the difference between two readings of one moment, not a property of either. A
    /// card that took a second to appear in the file, taken down two seconds into the run, leaves
    /// the same one second of gap.
    /// </summary>
    [Fact]
    public void Measures_the_gap_between_the_two_readings_of_the_same_moment()
    {
        var plan = FilmPlan.Build(
            Timeline(Take([(1, 3000, 5000)], slateEndedAtMs: 2000)),
            Steps(0),
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: new Dictionary<int, int> { [0] = 1000 });

        Assert.Equal(2000, plan.Segments[0].FromMs);
    }

    /// <summary>
    /// The gap runs both ways. A recorder already running when the card went up holds the card
    /// later in its file than the clock says; a first step left at the clock's reading would open
    /// the film on the card itself.
    /// </summary>
    [Fact]
    public void Moves_a_take_forward_when_its_file_runs_ahead_of_its_clock()
    {
        var plan = FilmPlan.Build(
            Timeline(Take([(1, 4230, 5000)], slateEndedAtMs: 4112)),
            Steps(0),
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: new Dictionary<int, int> { [0] = 4520 });

        Assert.Equal(4638, plan.Segments[0].FromMs);
    }

    // --- keeping the clapperboard out of the film -------------------------------------------------

    /// <summary>
    /// Why this test exists: the margin measured on a real take between the card coming down and
    /// the film beginning was 12 ms — less than a frame — and every error in lining the take up ate
    /// into it, so films opened on a flash of magenta. However the readings come out, the film now
    /// begins no sooner than <see cref="FilmPlan.SlateClearanceMs"/> after the card is gone.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Begins_the_film_well_clear_of_the_card_when_the_first_step_followed_it_by_only_12_ms()
    {
        // The card came down at 4000 on the run's clock and is gone at 1500 in the file, so the file
        // runs 2500 behind; the first step began 12 ms after the clap.
        var plan = FilmPlan.Build(
            Timeline(Take([(1, 4012, 6000), (2, 6000, 8000)], slateEndedAtMs: 4000)),
            Steps(0),
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: new Dictionary<int, int> { [0] = 1500 });

        Assert.Equal(1500 + FilmPlan.SlateClearanceMs, plan.Segments[0].FromMs);
        Assert.Equal(5500, plan.Segments[^1].ToMs);
    }

    /// <summary>
    /// Why this test exists: moving the start of the film without moving the step would leave the
    /// step's narration pointing at a moment that is no longer in the film, and the first sentence
    /// of the film would silently vanish. The clip has to stay, at the very start of the film.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_the_first_sentence_when_the_film_is_moved_clear_of_the_card()
    {
        var plan = FilmPlan.Build(
            Timeline(Take([(1, 4012, 6000)], slateEndedAtMs: 4000)),
            Steps(0),
            Voice([(1, [800])]),
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: new Dictionary<int, int> { [0] = 1500 });

        Assert.Single(plan.Clips);
        Assert.Equal(0, plan.Clips[0].AtMs);
    }

    /// <summary>
    /// Why this test exists: the clearance is a floor, not a shift. A take whose first step is
    /// already far from the card — every take recorded with the pause after the clap — must come
    /// out exactly as it did before, or every existing film would move.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_a_first_step_that_is_already_clear_of_the_card_where_it_is()
    {
        var plan = FilmPlan.Build(
            Timeline(Take([(1, 4300, 6000)], slateEndedAtMs: 4000)),
            Steps(0),
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: new Dictionary<int, int> { [0] = 1500 });

        Assert.Equal(1800, plan.Segments[0].FromMs);
    }

    /// <summary>
    /// Why this test exists: every take carries its own card, so a story that changes identity
    /// partway can flash magenta at the head of its second take as easily as its first. Each take
    /// is kept clear of its own card.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Keeps_every_take_clear_of_its_own_card()
    {
        var plan = FilmPlan.Build(
            Timeline(
                Take([(1, 4012, 6000)], slateEndedAtMs: 4000),
                Take([(2, 900, 3000)], take: 1, slateEndedAtMs: 880)),
            Steps(0),
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: new Dictionary<int, int> { [0] = 1500, [1] = 2000 });

        Assert.Equal(1500 + FilmPlan.SlateClearanceMs, plan.Segments[0].FromMs);
        Assert.Equal(2000 + FilmPlan.SlateClearanceMs, plan.Segments[1].FromMs);
    }

    /// <summary>
    /// Why this test exists: the rule on its own — a step starting inside the clearance moves whole
    /// to its edge, keeping its length; the next step takes up the difference by starting later and
    /// still ending where it did; anything after that is untouched, so the take's end stays put.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Moves_the_step_inside_the_clearance_and_lets_the_next_one_absorb_it()
    {
        var cleared = FilmPlan.ClearOfSlate(
            [
                new TimelineStepEntry(1, 1512, 1530, 2000),
                new TimelineStepEntry(2, 2000, 2500, 3000),
                new TimelineStepEntry(3, 3000, 3500, 4000),
            ],
            slateGoneAtMs: 1500);

        Assert.Equal(new TimelineStepEntry(1, 1580, 1598, 2068), cleared[0]);
        Assert.Equal(new TimelineStepEntry(2, 2068, 2500, 3000), cleared[1]);
        Assert.Equal(new TimelineStepEntry(3, 3000, 3500, 4000), cleared[2]);
    }

    /// <summary>
    /// Why this test exists: two short steps both inside the clearance were once both moved to its
    /// edge, landing on the same moment — the first became zero-length and its narration was
    /// spoken on top of the second's. Early steps move together, keeping their order and lengths.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Never_squeezes_two_early_steps_onto_the_same_moment()
    {
        var cleared = FilmPlan.ClearOfSlate(
            [
                new TimelineStepEntry(1, 1505, 1510, 1520),
                new TimelineStepEntry(2, 1520, 1530, 1600),
                new TimelineStepEntry(3, 1600, 2000, 3000),
            ],
            slateGoneAtMs: 1500);

        Assert.Equal(new TimelineStepEntry(1, 1580, 1585, 1595), cleared[0]);
        Assert.Equal(new TimelineStepEntry(2, 1595, 1605, 1675), cleared[1]);
        Assert.Equal(new TimelineStepEntry(3, 1675, 2000, 3000), cleared[2]);
        Assert.All(cleared, s => Assert.True(s.EndMs > s.StartMs));
    }

    /// <summary>
    /// Why this test exists: a take with no card found has nothing to keep clear of, and inventing
    /// one would move films that were never at risk.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_steps_alone_when_there_is_no_card()
    {
        var steps = new[] { new TimelineStepEntry(1, 12, 30, 2000) };

        Assert.Equal(steps, FilmPlan.ClearOfSlate(steps, slateGoneAtMs: null));
    }

    /// <summary>
    /// A recording with no card is left exactly as it is. Guessing would be worse than doing
    /// nothing: the render that produced it either predates clapperboards or was made by something
    /// that does not use one, and a made-up offset is indistinguishable from a measured one.
    /// </summary>
    [Fact]
    public void Leaves_a_take_with_no_clapperboard_exactly_as_it_is()
        => Assert.Equal(1000, Plan([Take([(1, 1000, 3000)], closedAtMs: 10_000)]).Segments[0].FromMs);

    /// <summary>
    /// Subtitles are read, not heard: the brand appears as it is spelled, with its inflection,
    /// and never as the brackets the story was written with.
    /// </summary>
    [Fact]
    public void Subtitles_show_the_brand_as_it_is_written()
    {
        var pronunciation = new Pronunciation(new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["app"] = new Dictionary<string, string> { ["default"] = "Zorbic", ["pl"] = "Zorpik" },
        });
        var told = Steps(0) with
        {
            Steps = [new StepEntry(1, "action", new Dictionary<string, LineEntry>
            {
                ["en"] = new(null, ["Log in to [[app]]a."]),
            })],
        };

        var plan = FilmPlan.Build(
            Timeline(Take([(1, 0, 3000)])),
            pronunciation.Write(told),
            Voice([(1, [1000])]),
            "en",
            paragraphPauseMs: 400);

        Assert.Contains("Log in to Zorbica.", Subtitles.ToText(plan));
    }

    // --- material ------------------------------------------------------------------------------

    private static FilmPlan Plan(
        TimelineTakeEntry[] takes,
        VoiceDocument? voice = null,
        int skipUntilStep = 0)
        => FilmPlan.Build(Timeline(takes), Steps(skipUntilStep), voice, "en", paragraphPauseMs: 400);

    /// <summary>
    /// The still picture of a step that closes in has to come from the close-up, not from the frame
    /// on its edge.
    /// <para>
    /// A moment becomes a frame number downstream, and a moment one millisecond inside the step
    /// rounds to the frame on the boundary — which belongs to the next shot. Found on a desktop
    /// example: the close-up step's picture came out wide, while its control crop had been worked
    /// out against the close-up, so the crop landed nowhere near the key it was meant to show.
    /// </para>
    /// <para>
    /// The gap here is the one a real step has when the narrator finished first: a beat, about three
    /// hundred milliseconds. Anything wider hides the fault.
    /// </para>
    /// </summary>
    [Fact]
    public void Takes_the_picture_of_a_close_up_from_inside_the_close_up()
    {
        var plan = Tight([(1, 0, 4000, (900, 500, 120, 40))], closeUp: 1);

        var shot = plan.Segments.Single(s => s.Shot is not null);
        var from = Film(plan, shot);

        Assert.InRange(plan.Frames[0].AtMs, from, from + (shot.ToMs - shot.FromMs) - FrameRoom);
    }

    /// <summary>
    /// And it is still taken after the action rather than with it, so a screen that is a moment
    /// behind has caught up. The two rules pull opposite ways; this is the one that loses when the
    /// step is short.
    /// </summary>
    [Fact]
    public void Still_waits_after_the_action_when_the_step_leaves_room_for_it()
    {
        var plan = Tight([(1, 0, 6000, (900, 500, 120, 40))], closeUp: null, actionEndsMsBeforeEnd: 4000);

        Assert.InRange(plan.Frames[0].AtMs, 2000 + 150, 2000 + 400);
    }

    /// <summary>
    /// A held step is the story saying the screen was still moving when the words ran out, so its
    /// picture belongs on the far side of the hold. Taken before it, the picture shows the animation
    /// halfway through — exactly what the hold exists to let the viewer see the end of.
    /// </summary>
    [Fact]
    public void Takes_the_picture_of_a_held_step_after_the_hold()
    {
        var held = Tight([(1, 0, 6000, null)], closeUp: null, actionEndsMsBeforeEnd: 2000, holdMs: 900);
        var plain = Tight([(1, 0, 6000, null)], closeUp: null, actionEndsMsBeforeEnd: 2000);

        Assert.Equal(plain.Frames[0].AtMs + 900, held.Frames[0].AtMs);
    }

    /// <summary>
    /// And never past the step, however long the hold says. A hold longer than the step is a story
    /// that was edited without re-recording, and the picture still has to come from this step.
    /// </summary>
    [Fact]
    public void Keeps_a_held_step_picture_inside_the_step()
    {
        var plan = Tight([(1, 0, 4000, null)], closeUp: null, actionEndsMsBeforeEnd: 310, holdMs: 9000);

        Assert.InRange(plan.Frames[0].AtMs, 3690, 4000 - FrameRoom);
    }

    /// <summary>Where a segment starts once everything before it has been joined.</summary>
    private static int Film(FilmPlan plan, FilmSegment segment)
        => plan.Segments
            .TakeWhile(s => s != segment)
            .Sum(s => s.ToMs - s.FromMs);

    /// <summary>Two frames at thirty a second — the room the picture keeps before a shot's edge.</summary>
    private const int FrameRoom = 66;

    /// <summary>
    /// A plan whose steps end soon after their action does, which is what a step looks like when the
    /// narrator finished before it did. <see cref="Framed"/> leaves half a second, and half a second
    /// is enough to hide anything that goes wrong at the edge.
    /// </summary>
    private static FilmPlan Tight(
        (int N, int From, int To, (int X, int Y, int W, int H)? Mark)[] steps,
        int? closeUp,
        int actionEndsMsBeforeEnd = 310,
        int holdMs = 0)
    {
        var take = new TimelineTakeEntry(
            0,
            "take-0.webm",
            0,
            [.. steps.Select(s => new TimelineStepEntry(
                s.N,
                s.From,
                s.To - actionEndsMsBeforeEnd,
                s.To,
                s.Mark is { } m ? [new TimelineMarkEntry(m.X, m.Y, m.W, m.H)] : null))],
            []);

        var story = new StepsDocument(
            Json.FormatVersion,
            "a-story",
            0,
            0,
            false,
            ["en"],
            new Dictionary<string, string>(),
            [.. steps.Select(s => new StepEntry(
                s.N,
                "action",
                null,
                closeUp is { } wanted && (wanted == 0 || wanted == s.N) ? true : null,
                holdMs > 0 ? holdMs : null))]);

        return FilmPlan.Build(
            Timeline(take),
            story,
            voice: null,
            "en",
            paragraphPauseMs: 400,
            slateFoundAtMs: null,
            leadInMs: 0,
            pictureWidth: 1920,
            pictureHeight: 1080);
    }

    /// <summary>
    /// A plan for a story whose steps touched something. <paramref name="closeUp"/> is the step
    /// number that asks to close in, <c>0</c> for every step, or <c>null</c> for none.
    /// </summary>
    private static FilmPlan Framed(
        (int N, int From, int To, (int X, int Y, int W, int H)? Mark)[] steps,
        int? closeUp)
        // The action ends before the step does, as it does in any real run: the step goes on
        // waiting for the narrator. A still picture is taken between the two, so material where
        // they coincide produces no picture at all and nothing about framing can be argued.
        => Tight(steps, closeUp, actionEndsMsBeforeEnd: 500);

    private static TimelineDocument Timeline(params TimelineTakeEntry[] takes)
        => new(Json.FormatVersion, takes);

    private static TimelineTakeEntry Take(
        (int N, int From, int To)[] steps,
        (int From, int To)[]? cuts = null,
        int closedAtMs = 0,
        int take = 0,
        int? slateEndedAtMs = null)
        => new(
            take,
            $"take-{take}.webm",
            closedAtMs,
            [.. steps.Select(s => new TimelineStepEntry(s.N, s.From, s.To, s.To))],
            [.. (cuts ?? []).Select(c => new TimelineCutEntry(c.From, c.To))],
            slateEndedAtMs);

    private static VoiceDocument Voice((int N, int[] Clips)[] steps)
        => new(
            Json.FormatVersion,
            "a-story",
            new Dictionary<string, VoiceLanguage>
            {
                ["en"] = new("a-voice",
                [
                    .. steps.Select(s => new VoiceStepEntry(
                        s.N,
                        s.Clips.Sum(),
                        [.. s.Clips.Select((ms, i) => new VoiceClip($"voice/en/{s.N}-{i}.wav", ms))])),
                ]),
            },
            new Dictionary<string, int>());

    private static StepsDocument Steps(int skipUntilStep)
        => new(Json.FormatVersion, "a-story", 0, skipUntilStep, false, ["en"], new Dictionary<string, string>(), []);
}

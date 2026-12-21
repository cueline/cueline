using Cueline.Cli.Commands;

namespace Cueline.Tests;

/// <summary>Where a queue recorded in one Windows Sandbox stands, film by film, whatever stops it.</summary>
public sealed class IsolatedQueueTallyTests
{
    [Fact]
    public void Every_film_starts_with_no_time_spent_and_nothing_settled()
    {
        var tally = new IsolatedQueueTally(["a", "b"]);

        Assert.Equal(TimeSpan.Zero, tally.Spent["a"]);
        Assert.Equal(TimeSpan.Zero, tally.Spent["b"]);
        Assert.Empty(tally.Settled);
        Assert.Empty(tally.ToRecord);
        Assert.Empty(tally.CutOnly);
    }

    /// <summary>
    /// Why: a film that did not come out of the Sandbox is reported with the time it really took there,
    /// narration included, and as skipped or failed as the Sandbox said — not as a film that never started.
    /// </summary>
    [Fact]
    public void A_film_not_recorded_is_settled_with_all_the_time_it_took()
    {
        var tally = new IsolatedQueueTally(["a", "b", "c"]);
        tally.Spent["a"] = TimeSpan.FromSeconds(20);

        tally.Recorded(new QueuedRecording("a", false, false, "the page did not load", TimeSpan.FromSeconds(40)), "the page did not load");
        tally.Recorded(QueuedRecording.Skip("b", "STOP"), "STOP");
        tally.Recorded(new QueuedRecording("c", true, false, null, TimeSpan.FromSeconds(30)), null);

        Assert.Equal(new QueuedFilm("a", QueueOutcome.Failed, TimeSpan.FromMinutes(1), "the page did not load"), tally.Settled["a"]);
        Assert.Equal(new QueuedFilm("b", QueueOutcome.Skipped, TimeSpan.Zero, "STOP"), tally.Settled["b"]);
        Assert.False(tally.Settled.ContainsKey("c"));
        Assert.Equal(TimeSpan.FromSeconds(30), tally.Spent["c"]);
    }

    /// <summary>
    /// Why: a halt after the Sandbox started leaves the films already said to be recorded; only the
    /// films not yet said are skipped, with the reason the queue stopped.
    /// </summary>
    [Fact]
    public void A_halt_skips_only_the_films_not_yet_said()
    {
        var tally = new IsolatedQueueTally(["done", "said", "variant", "left"]);
        tally.Settled["done"] = new QueuedFilm("done", QueueOutcome.Failed, TimeSpan.FromSeconds(5), "no voice");
        tally.ToRecord.Add("said");
        tally.CutOnly.Add("variant");

        tally.Halt("stopped after 'done' failed", stopped: false);

        Assert.Equal(["said"], tally.ToRecord);
        Assert.Equal(["variant"], tally.CutOnly);
        Assert.Equal(QueueOutcome.Failed, tally.Settled["done"].Outcome);
        Assert.Equal(new QueuedFilm("left", QueueOutcome.Skipped, TimeSpan.Zero, "stopped after 'done' failed"), tally.Settled["left"]);
        Assert.Equal(2, tally.Settled.Count);
    }

    /// <summary>
    /// Why: a STOP before the Sandbox started stops the films already said as well — recording them
    /// would be most of the queue's time — and says their narration is kept, with the time it took.
    /// </summary>
    [Fact]
    public void A_stop_before_the_sandbox_skips_the_said_films_too_and_keeps_their_narration()
    {
        var tally = new IsolatedQueueTally(["said", "variant", "left"]);
        tally.Spent["said"] = TimeSpan.FromSeconds(12);
        tally.ToRecord.Add("said");
        tally.CutOnly.Add("variant");

        tally.Halt("STOP", stopped: true);

        Assert.Empty(tally.ToRecord);
        Assert.Empty(tally.CutOnly);
        Assert.Equal(new QueuedFilm("said", QueueOutcome.Skipped, TimeSpan.FromSeconds(12), "STOP (its narration is kept)"), tally.Settled["said"]);
        Assert.Equal("STOP (its narration is kept)", tally.Settled["variant"].Reason);
        Assert.Equal(new QueuedFilm("left", QueueOutcome.Skipped, TimeSpan.Zero, "STOP"), tally.Settled["left"]);
    }
}

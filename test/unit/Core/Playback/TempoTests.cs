namespace Cueline.Tests;

public sealed class TempoTests
{
    /// <summary>
    /// Fields that handle their own key events drop characters when typing arrives with no gap,
    /// and the run then waits for a screen that never loads. This is the one value that must not
    /// be optimised away.
    /// </summary>
    [Fact]
    public void Never_types_with_no_gap_at_all()
        => Assert.True(Tempo.Fast.TypingDelay > TimeSpan.Zero);

    [Fact]
    public void Types_faster_when_nobody_is_watching()
        => Assert.True(Tempo.Fast.TypingDelay < Tempo.Human.TypingDelay);

    [Fact]
    public void Knows_when_there_is_nobody_to_wait_for()
    {
        Assert.True(Tempo.Human.HasAudience);
        Assert.False(Tempo.Fast.HasAudience);
    }

    [Fact]
    public void Lets_one_value_be_changed_without_restating_the_rest()
    {
        var slower = Tempo.Human with { TypingDelay = TimeSpan.FromMilliseconds(110) };

        Assert.Equal(TimeSpan.FromMilliseconds(110), slower.TypingDelay);
        Assert.Equal(Tempo.Human.CursorTravel, slower.CursorTravel);
    }
}

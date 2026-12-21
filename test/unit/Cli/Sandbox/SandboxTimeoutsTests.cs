using Cueline.Cli.Sandbox;

namespace Cueline.Tests;

/// <summary>How long <c>cueline render --isolated</c> waits for the Sandbox, from the minutes it was given.</summary>
public sealed class SandboxTimeoutsTests
{
    /// <summary>Why: the whole run gets the minutes asked for; the Sandbox's own start keeps its fixed allowance.</summary>
    [Fact]
    public void The_run_gets_the_minutes_asked_for()
    {
        var timeouts = SandboxTimeouts.For(30);

        Assert.Equal(TimeSpan.FromMinutes(30), timeouts.Total);
        Assert.Equal(TimeSpan.FromMinutes(5), timeouts.Start);
        Assert.True(timeouts.Poll < timeouts.Kick);
    }

    /// <summary>Why: zero or fewer minutes would give up before the Sandbox had started; a minute is the least it waits.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Never_less_than_a_minute(int minutes)
        => Assert.Equal(TimeSpan.FromMinutes(1), SandboxTimeouts.For(minutes).Total);
}

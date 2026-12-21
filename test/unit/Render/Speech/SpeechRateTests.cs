using Cueline.Render;
using Cueline.Render.Speech;

namespace Cueline.Tests;

/// <summary>How fast a voice reads, as cueline.json writes it and every service is sent it.</summary>
public sealed class SpeechRateTests
{
    /// <summary>Why: one setting serves every service, written as a percentage or as a multiplier.</summary>
    [Theory]
    [InlineData("-8%", 0.92)]
    [InlineData("+10%", 1.1)]
    [InlineData("10%", 1.1)]
    [InlineData(" 0.92 ", 0.92)]
    [InlineData("1.5", 1.5)]
    public void Reads_a_percentage_or_a_multiplier(string rate, double multiplier)
    {
        Assert.True(SpeechRate.TryMultiplier(rate, out var read));
        Assert.Equal(multiplier, read, 6);
        Assert.Equal(multiplier, SpeechRate.Multiplier(rate), 6);
    }

    /// <summary>Why: a pace of nothing, a word, or a decimal comma is a typo, refused when the configuration is read.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("-100%")]
    [InlineData("abc")]
    [InlineData("1,5")]
    [InlineData("")]
    [InlineData(null)]
    public void Refuses_what_is_not_a_pace(string? rate)
    {
        Assert.False(SpeechRate.TryMultiplier(rate, out _));

        if (rate is not null)
            Assert.Throws<RenderException>(() => SpeechRate.Multiplier(rate));
    }
}

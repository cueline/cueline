using Cueline.Render.Spoken;

namespace Cueline.Tests;

/// <summary>A version said as its numbers and the word for the dot in the language of the paragraph.</summary>
public sealed class SpeechAdapterVersionTests
{
    [Theory]
    [InlineData("pl", "0 kropka 2 kropka 0")]
    [InlineData("pl-PL", "0 kropka 2 kropka 0")]
    [InlineData("de", "0 Punkt 2 Punkt 0")]
    [InlineData("fr", "0 point 2 point 0")]
    [InlineData("es", "0 punto 2 punto 0")]
    [InlineData("it", "0 punto 2 punto 0")]
    [InlineData("pt", "0 ponto 2 ponto 0")]
    [InlineData("pt-BR", "0 ponto 2 ponto 0")]
    [InlineData("nl", "0 punt 2 punt 0")]
    [InlineData("cs", "0 tečka 2 tečka 0")]
    [InlineData("uk", "0 крапка 2 крапка 0")]
    [InlineData("en", "0 point 2 point 0")]
    [InlineData("ja", "0 point 2 point 0")]
    public void The_dot_is_said_in_the_language_of_the_paragraph(string language, string expected)
        => Assert.Equal(expected, SpeechAdapter.Version("v0.2.0", Language.Parse(language)));

    [Theory]
    [InlineData("v1.2", "1 kropka 2")]
    [InlineData("V1.2", "1 kropka 2")]
    [InlineData("1.2", "1 kropka 2")]
    [InlineData("  v1.2  ", "1 kropka 2")]
    [InlineData("v", "v")]
    [InlineData("va.1", "va kropka 1")]
    [InlineData("V.1", "V kropka 1")]
    [InlineData("vv1", "vv1")]
    [InlineData("7", "7")]
    [InlineData("1..2", "1 kropka 2")]
    [InlineData(".1.2.", "1 kropka 2")]
    [InlineData("1. 2 .3", "1 kropka 2 kropka 3")]
    [InlineData("", "")]
    [InlineData("...", "")]
    public void Only_a_v_before_a_digit_is_dropped_and_empty_parts_vanish(string written, string expected)
        => Assert.Equal(expected, SpeechAdapter.Version(written, Language.Parse("pl")));
}

using Cueline.Selenium;

namespace Cueline.Tests;

/// <summary>What a Selenium run draws into the page, decided as a Playwright run decides it.</summary>
public sealed class SeleniumOptionsTests
{
    /// <summary>A measuring run plays at a viewer's pace but films nothing: no cursor drawn into the page.</summary>
    [Fact]
    public void Draws_no_cursor_on_a_run_that_is_neither_filmed_nor_photographed()
    {
        Assert.False(new SeleniumOptions { Tempo = Tempo.Human }.ShowCursor);
        Assert.True(new SeleniumOptions { Tempo = Tempo.Human, VideoDirectory = "record" }.ShowCursor);
        Assert.True(new SeleniumOptions { Tempo = Tempo.Human, FramesFolder = "frames" }.ShowCursor);
        Assert.False(new SeleniumOptions { Tempo = Tempo.Fast, VideoDirectory = "record" }.ShowCursor);
    }
}

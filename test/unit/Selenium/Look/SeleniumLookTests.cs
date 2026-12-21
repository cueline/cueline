using Cueline.Selenium;

namespace Cueline.Tests;

/// <summary>The Selenium side of <see cref="LookTests"/>: the look a run nobody watches uses.</summary>
public sealed class SeleniumLookTests
{
    /// <summary>Why: a plain test run injects nothing into the application, and letting the light back up costs nothing.</summary>
    [Fact]
    public void Does_nothing_when_nobody_is_watching()
        => Assert.True(ISeleniumLook.Hidden.ReleaseAsync().IsCompletedSuccessfully);

    /// <summary>Why: a step without an element is a mistake in the story, said at once even on a run nobody watches.</summary>
    [Fact]
    public async Task Refuses_a_step_without_an_element()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => ISeleniumLook.Hidden.ScrollToAsync(null!, TimeSpan.FromMilliseconds(100)));
        await Assert.ThrowsAsync<ArgumentNullException>(() => ISeleniumLook.Hidden.LightAsync(null!));
    }
}

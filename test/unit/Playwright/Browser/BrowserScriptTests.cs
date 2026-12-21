using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary>
/// <see cref="BrowserScript.DrawAsync"/>: a drawing whose document is thrown away by a navigation is
/// let go; anything else still fails the run.
/// </summary>
public sealed class BrowserScriptTests
{
    /// <summary>
    /// Why: a click on a link that opens another page tears down the document while the cursor is
    /// still being released in it, and Playwright reports that with the call in front of the words —
    /// "Page.EvaluateAsync: Execution context was destroyed". A local page navigates fast enough to
    /// hit it every time, and failing the film over a cosmetic drawing would be the wrong way round.
    /// </summary>
    [Theory]
    [InlineData("Execution context was destroyed, most likely because of a navigation")]
    [InlineData("Page.EvaluateAsync: Execution context was destroyed, most likely because of a navigation")]
    public async Task A_drawing_whose_document_went_away_is_let_go(string message)
    {
        var drawn = await BrowserScript.DrawAsync(() => throw new PlaywrightException(message));

        Assert.False(drawn);
    }

    [Fact]
    public async Task A_drawing_that_finishes_says_so()
        => Assert.True(await BrowserScript.DrawAsync(() => Task.CompletedTask));

    [Fact]
    public async Task A_closed_page_is_a_real_failure()
        => await Assert.ThrowsAsync<PlaywrightException>(
            () => BrowserScript.DrawAsync(() => throw new PlaywrightException("Target page, context or browser has been closed")));
}

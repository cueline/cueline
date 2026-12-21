using Microsoft.Playwright;

namespace Cueline.Tests;

/// <summary><c>Step.Redact(() => locator)</c>: a cover over an element a Playwright locator finds.</summary>
public sealed class PlaywrightRedactionsTests
{
    /// <summary>
    /// Why: the locator is looked up when the step runs, not when the story is read — the story is read
    /// with no browser at all — so the step keeps a way to find it, as an element redaction.
    /// </summary>
    [Fact]
    public void A_locator_becomes_an_element_cover_found_when_the_step_runs()
    {
        var asked = 0;

        var step = Step.Still().Redact(() =>
        {
            asked++;

            return null!;
        });

        var redaction = Assert.Single(step.Redactions);

        Assert.Equal(RedactionKind.Element, redaction.Kind);
        Assert.Equal(0, asked);

        redaction.Find!();

        Assert.Equal(1, asked);
    }

    [Fact]
    public void A_missing_locator_is_refused()
        => Assert.Throws<ArgumentNullException>(() => Step.Still().Redact((Func<ILocator>)null!));
}

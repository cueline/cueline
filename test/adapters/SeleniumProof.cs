using OpenQA.Selenium;

namespace Cueline;

/// <summary>
/// What the Selenium adapter stories share, compiled into each of them: the Selenium side of
/// <c>Proof</c> (Proof.cs), which the Playwright adapter stories share.
/// </summary>
internal static class SeleniumProof
{
    /// <summary>
    /// The same page as <c>Proof.Page</c>: a title and nothing else, so these tests can fail for no
    /// reason but the test framework.
    /// </summary>
    internal static string Page =>
        "data:text/html," + Uri.EscapeDataString("<title>cueline adapter</title><p>a page</p>");

    /// <summary>
    /// A step that can only pass if the story really ran: it asks the browser what it is looking at.
    /// A framework that quietly declines to run an inherited test method reports success and no tests at all.
    /// </summary>
    internal static Func<Task> ThePageOpenedAsync(Func<IWebDriver> driver) => () =>
    {
        var title = driver().Title;

        if (title != "cueline adapter")
            throw new CuelineException($"The browser is looking at '{title}', not at the story's page.");

        return Task.CompletedTask;
    };
}

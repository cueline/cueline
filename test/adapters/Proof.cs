using Microsoft.Playwright;

namespace Cueline;

/// <summary>
/// What the three adapter stories share, compiled into each of them.
/// <para>
/// Linked rather than packaged: a fourth project existing only to be referenced by three test
/// projects is more machinery than the twenty lines it would hold.
/// </para>
/// </summary>
internal static class Proof
{
    /// <summary>
    /// A page with a title, and nothing else. No server, no file, no example borrowed from
    /// elsewhere in the repository — these tests are about the test framework and should be capable
    /// of failing for no other reason.
    /// <para>
    /// Escaped for a URL rather than for a form. <c>WebUtility.UrlEncode</c> writes a space as
    /// <c>+</c>, which in a data URL is a literal plus sign, and the page arrives titled
    /// "cueline+adapter".
    /// </para>
    /// </summary>
    internal static string Page =>
        "data:text/html," + Uri.EscapeDataString("<title>cueline adapter</title><p>a page</p>");

    /// <summary>
    /// A step that can only pass if the story really ran: it asks the browser what it is looking at.
    /// <para>
    /// This is the whole point of these three projects. A framework that quietly declines to run
    /// a test method it inherited from another assembly reports success and no tests at all, which
    /// is exactly how it was found the first time — by a story that never ran and a suite that said
    /// everything was fine.
    /// </para>
    /// </summary>
    internal static Func<Task> ThePageOpenedAsync(Func<IPage> page) => async () =>
    {
        var title = await page().TitleAsync();

        if (title != "cueline adapter")
            throw new CuelineException($"The browser is looking at '{title}', not at the story's page.");
    };
}

using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// Telling the application it is being filmed, and letting a project say anything else the page
/// needs to know before it loads.
/// <para>
/// Both go in as init scripts, which run before the page's own on every navigation — so they hold
/// from the first frame rather than from after a reload, and they survive a new take.
/// </para>
/// </summary>
internal static class Filming
{
    /// <summary>
    /// Puts Cueline's own notice into the page, and then whatever the project asked for.
    /// <para>
    /// The project's script goes in second on purpose: it can see that it is being filmed and act
    /// on it, which is the wrong way round if it runs first.
    /// </para>
    /// </summary>
    /// <param name="page">The page, before it has navigated anywhere.</param>
    /// <param name="filmed">Whether there is a camera. False tells the application nothing at all.</param>
    /// <param name="script">The project's own init script, or <c>null</c>.</param>
    internal static async Task PrepareAsync(IPage page, bool filmed, string? script)
    {
        if (filmed)
            await BrowserScript.InjectAsync(page, BrowserScripts.Filming);

        if (!string.IsNullOrWhiteSpace(script))
        {
            await page.AddInitScriptAsync(script);

            // Run at once as well only on a page that is somewhere. A fresh page is on about:blank,
            // where the browser refuses the very things a project script is for — localStorage
            // throws SecurityError — and the browser would never open. The init script covers the
            // first real page anyway.
            if (page.Url != BlankPage)
                await page.EvaluateAsync(script);
        }
    }

    /// <summary>What a page that has not navigated anywhere yet calls itself.</summary>
    private const string BlankPage = "about:blank";

}

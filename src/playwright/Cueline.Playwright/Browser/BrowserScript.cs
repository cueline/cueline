using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// The scripts Cueline draws with, and the one way they get into a page.
/// <para>
/// Injected twice over, on purpose: once as an init script so it survives every navigation from
/// here on, and once directly because the page in front of us has already loaded and would
/// otherwise stay bare until somebody navigated. Each script guards its own second run.
/// </para>
/// </summary>
internal static class BrowserScript
{
    /// <summary>Puts a script into a page, for this page and every page it becomes.</summary>
    internal static async Task InjectAsync(IPage page, string file)
    {
        var script = BrowserScripts.Read(typeof(BrowserScript).Assembly, file);

        await page.AddInitScriptAsync(script);

        // The init script is the part that has to succeed; it is already registered by now. The
        // direct run only serves the document in front of us, and if that document is being left,
        // the one replacing it gets the script from the init script anyway.
        await DrawAsync(() => page.EvaluateAsync(script));
    }

    /// <summary>
    /// Runs something that only draws, and lets it go if the document it draws into is thrown away
    /// by a navigation halfway through.
    /// <para>
    /// A click that leads to another page — a "Sign in" that goes to a login screen — tears down the
    /// document while the cursor is still being released or moved in it, and Playwright reports
    /// that as an error. The drawing is cosmetic and the document is gone, so there is nothing left
    /// to draw into; failing the whole recording over it would be the wrong way round. Only that
    /// one error is let through: a page, context or browser that has been closed is a real failure
    /// and still surfaces.
    /// </para>
    /// </summary>
    /// <returns>False when the document went away before the drawing finished.</returns>
    internal static async Task<bool> DrawAsync(Func<Task> draw)
    {
        try
        {
            await draw();

            return true;
        }
        // Contains, not StartsWith: Playwright puts the call in front of its message —
        // "Page.EvaluateAsync: Execution context was destroyed" — so the words are never first.
        catch (PlaywrightException e) when (e.Message.Contains(BrowserScripts.ContextDestroyed, StringComparison.Ordinal))
        {
            return false;
        }
    }
}

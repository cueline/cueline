using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// The scripts Cueline draws into a page — the cursor, the light, the clapperboard, the notice that the
/// page is filmed — run through WebDriver.
/// <para>
/// Plain WebDriver has no init scripts, so every call here carries the
/// script ahead of what it asks for. Each script returns at once when it is already in the page, so the
/// cost is a few kilobytes over a local socket — and a page that has navigated since the last step
/// draws again without anything having to notice that it did.
/// </para>
/// </summary>
internal static class Scripts
{
    /// <summary>
    /// Runs <paramref name="body"/> in the page with <paramref name="file"/> put there first, and hands
    /// back what it returned. A promise returned is waited for: WebDriver does.
    /// </summary>
    public static object? Run(IWebDriver driver, string file, string body, params object[] arguments)
        => Executor(driver).ExecuteScript(BrowserScripts.Read(typeof(Scripts).Assembly, file) + "\n" + body, arguments);

    /// <summary>
    /// Runs something that only draws, and lets it go when the document it draws into is replaced by
    /// a navigation halfway through — the same rule the Playwright package keeps. A click that leads to
    /// another page tears the document down while the cursor is still being released in it; failing a
    /// recording over a cosmetic call into a page nobody will see again would be the wrong way round.
    /// </summary>
    /// <returns>What the script returned, or <c>null</c> when the document went away before it finished.</returns>
    public static object? Draw(IWebDriver driver, string file, string body, params object[] arguments)
    {
        try
        {
            return Run(driver, file, body, arguments);
        }
        catch (WebDriverException e) when (IsNavigation(e))
        {
            return null;
        }
    }

    /// <summary>Whether an error is a document going away under a script, rather than a real failure.</summary>
    public static bool IsNavigation(WebDriverException e)
    {
        ArgumentNullException.ThrowIfNull(e);

        return e is StaleElementReferenceException
            || e.Message.Contains(BrowserScripts.ContextDestroyed, StringComparison.OrdinalIgnoreCase)
            || e.Message.Contains("Cannot find context", StringComparison.OrdinalIgnoreCase)
            || e.Message.Contains("Inspected target navigated", StringComparison.OrdinalIgnoreCase)
            || e.Message.Contains("document unloaded", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The driver's script executor; every driver Selenium ships is one.</summary>
    public static IJavaScriptExecutor Executor(IWebDriver driver)
        => driver switch
        {
            IJavaScriptExecutor executor => executor,
            null => throw new CuelineException("This driver cannot run scripts, so nothing can be drawn into its page."),
            _ => throw new CuelineException($"{driver.GetType().Name} cannot run scripts, so nothing can be drawn into its page."),
        };
}

using Microsoft.Playwright;

namespace Cueline.Tests;

public sealed class MissingBrowserTests
{
    private const string Missing =
        "Executable doesn't exist at C:\\Users\\me\\AppData\\Local\\ms-playwright\\chromium_headless_shell-1255\\chrome-win\\headless_shell.exe\n" +
        "╔════════════════════════════════════════════════════════════╗\n" +
        "║ Looks like Playwright was just installed or updated.       ║\n" +
        "║ Please run the following command to download new browsers: ║\n" +
        "║     pwsh bin/Debug/netX/playwright.ps1 install             ║\n" +
        "╚════════════════════════════════════════════════════════════╝";

    /// <summary>
    /// Why: an app moving to a new Playwright runs its stories through dotnet test, past cueline render's
    /// own check, and Playwright's message sends it to playwright.ps1. The hint names the Chromium build
    /// and the one command Cueline documents, as cueline render does.
    /// </summary>
    [Fact]
    public void A_missing_browser_names_the_build_and_cueline_install_browsers()
    {
        var explained = MissingBrowser.Explain(new PlaywrightException(Missing), "1.65.1");

        Assert.NotNull(explained);
        Assert.StartsWith("Playwright 1.65.1 drives Chromium 1255, which is not installed — run: cueline install browsers", explained.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Why: only the words change. The exception is still a PlaywrightException with Playwright's own as
    /// its inner one, and its text still holds Playwright's first line — code that recognises a missing
    /// browser by "Executable doesn't exist" (this repository's own tests skip on it) keeps working.
    /// </summary>
    [Fact]
    public void Keeps_the_type_the_original_and_playwrights_first_line()
    {
        var original = new PlaywrightException(Missing);

        var explained = MissingBrowser.Explain(original, "1.65.1");

        Assert.NotNull(explained);
        Assert.IsType<PlaywrightException>(explained);
        Assert.Same(original, explained.InnerException);
        Assert.Contains("Executable doesn't exist at C:\\Users\\me\\AppData\\Local\\ms-playwright\\chromium_headless_shell-1255", explained.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("playwright.ps1", explained.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: a path without a recognisable build still gets the command, only without the number.</summary>
    [Fact]
    public void A_path_without_a_build_still_gets_the_command()
    {
        var explained = MissingBrowser.Explain(new PlaywrightException("Executable doesn't exist at /opt/browsers/chrome"), "1.65.1");

        Assert.NotNull(explained);
        Assert.StartsWith("Playwright 1.65.1 drives the Chromium build it expects, which is not installed — run: cueline install browsers", explained.Message, StringComparison.Ordinal);
    }

    /// <summary>Why: every other launch failure goes on exactly as Playwright raised it.</summary>
    [Fact]
    public void Any_other_failure_is_left_alone()
    {
        Assert.Null(MissingBrowser.Explain(new PlaywrightException("Target page, context or browser has been closed")));
    }
}

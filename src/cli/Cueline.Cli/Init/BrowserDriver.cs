namespace Cueline.Cli;

/// <summary>The library that drives the browser in a web project made or changed by <c>cueline init</c>.</summary>
public enum BrowserDriver
{
    /// <summary>Playwright, through <c>Cueline.Playwright</c> and the framework's adapter. The default.</summary>
    Playwright,

    /// <summary>Selenium WebDriver, through <c>Cueline.Selenium</c> and the framework's adapter.</summary>
    Selenium,
}

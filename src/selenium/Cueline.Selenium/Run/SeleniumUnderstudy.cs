using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// The stage a story is handed before there is a browser, passing everything through once there is
/// one — so a story can mention its stage while it is being read with no browser at all. Asking it for
/// the driver before the browser is open fails, with the same explanation as on Playwright.
/// </summary>
internal sealed class SeleniumUnderstudy(Func<ISeleniumStage> stage) : SceneUnderstudy<ISeleniumStage>(stage), ISeleniumStage
{
    /// <inheritdoc />
    public IWebDriver Driver => Real.Driver;

    /// <inheritdoc />
    public ISeleniumLook Look => Real.Look;
}

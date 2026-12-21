using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// Where a story is played out in a browser Selenium drives: the driver in front of us, on top of
/// everything an <see cref="IScene"/> already is — the tempo, the cursor, the marks, the camera.
/// <para>
/// <b>Page objects are given this, not a driver.</b> A new take is a fresh browser — a new driver — so
/// a page object that kept the old one would be talking to a browser that has been closed. Asking the
/// stage each time removes the possibility, exactly as <c>IPlaywrightStage</c> does on Playwright.
/// </para>
/// </summary>
public interface ISeleniumStage : IScene
{
    /// <summary>The driver as it is right now.</summary>
    IWebDriver Driver { get; }

    /// <summary>
    /// How the picture is composed around the action, or <see cref="ISeleniumLook.Hidden"/> when nobody
    /// is watching.
    /// </summary>
    ISeleniumLook Look { get; }

    /// <inheritdoc />
    Task IScene.ReleaseLookAsync(CancellationToken cancellationToken) => Look.ReleaseAsync(cancellationToken);
}

using OpenQA.Selenium;

namespace Cueline.Selenium;

/// <summary>
/// The cursor the viewer sees, drawn into a page Selenium drives by <c>cursor.js</c>. See <see cref="ICursor"/>
/// for why one has to be drawn at all.
/// </summary>
public sealed class SeleniumCursor : ICursor
{
    private readonly IWebDriver _driver;
    private readonly string _mark;

    /// <summary>A cursor in the page <paramref name="driver"/> is on, whose clicks leave <paramref name="click"/> — the red ring when it is <c>null</c>.</summary>
    public SeleniumCursor(IWebDriver driver, ClickMark? click = null)
    {
        _driver = driver ?? throw new ArgumentNullException(nameof(driver));

        // Read by cursor.js when it draws the ring, so it goes in first, on every call: a new document
        // has forgotten it along with everything else.
        _mark = click is null ? string.Empty : BrowserScripts.ClickMarkSetting(click) + "\n";
    }

    /// <summary>
    /// Sets the cursor travelling and returns once it has arrived.
    /// <para>
    /// The script is started and <b>not</b> waited for in the page. WebDriver runs one command at a time,
    /// and the real pointer travels in a command of its own (see <c>ElementTarget.MovePointerAsync</c>):
    /// a script that waited for the animation would hold the pointer back until the drawn cursor had
    /// arrived, and the two would travel one after the other. Started here, synchronously — before the
    /// camera starts the pointer — the two travel together, as they do on Playwright.
    /// </para>
    /// </summary>
    public Task MoveToAsync(double x, double y, TimeSpan duration, CancellationToken cancellationToken = default)
    {
        var durationMs = (int)duration.TotalMilliseconds;

        Scripts.Draw(
            _driver,
            BrowserScripts.Cursor,
            _mark + "window.__cuelineCursor.moveTo(arguments[0], arguments[1], arguments[2]); return true;",
            x,
            y,
            durationMs);

        return durationMs > 0 ? Task.Delay(durationMs, cancellationToken) : Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task PressAsync(CancellationToken cancellationToken = default)
    {
        Scripts.Draw(_driver, BrowserScripts.Cursor, _mark + "window.__cuelineCursor.press();");

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ReleaseAsync(CancellationToken cancellationToken = default)
    {
        // Very often the release of the click that navigated: the new document draws its cursor released.
        Scripts.Draw(_driver, BrowserScripts.Cursor, _mark + "window.__cuelineCursor.release();");

        return Task.CompletedTask;
    }
}

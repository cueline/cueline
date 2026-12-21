using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// A cursor drawn into the page under test. See <see cref="ICursor"/> for why one has to be.
/// </summary>
public sealed class PlaywrightCursor : ICursor
{
    private readonly IPage _page;
    private readonly ClickMark? _click;
    private bool _injected;

    /// <summary>A cursor whose clicks leave <paramref name="click"/>, or the red ring when it is <c>null</c>.</summary>
    /// <param name="page">The page to draw into.</param>
    /// <param name="click">The ring a click leaves, or <c>null</c> for the red one.</param>
    public PlaywrightCursor(IPage page, ClickMark? click = null)
    {
        _page = page ?? throw new ArgumentNullException(nameof(page));
        _click = click;
    }

    /// <inheritdoc />
    public async Task MoveToAsync(double x, double y, TimeSpan duration, CancellationToken cancellationToken = default)
    {
        await EnsureAsync();

        // Tried again rather than let go, unlike press and release. A move cut short by the previous
        // step's navigation is a move the new page never saw: the cursor would sit in its corner
        // while the click lands somewhere else, which the viewer does see. A second evaluation waits
        // for the new document, where the init script has already put the cursor back. A few tries
        // and no more, for a page that redirects through several documents in a row; past that the
        // step goes on without the drawn move rather than failing the film.
        for (var attempt = 0; attempt < MoveAttempts; attempt++)
        {
            // Coordinates go over as double and never as float: Playwright's .NET binding serialises
            // float as an empty object, which arrives in the browser as NaN, produces a transform the
            // browser rejects without complaint, and leaves the cursor in the corner for the whole
            // film. The script throws on anything that is not a finite number so that the mistake
            // surfaces here instead of in the footage.
            var moved = await BrowserScript.DrawAsync(() => _page.EvaluateAsync(
                "([x, y, d]) => window.__cuelineCursor.moveTo(x, y, d)",
                new object[] { x, y, (int)duration.TotalMilliseconds }));

            if (moved)
                return;
        }
    }

    /// <inheritdoc />
    public async Task PressAsync(CancellationToken cancellationToken = default)
    {
        await EnsureAsync();

        // Let go if the document is being left: the press belongs to a page nobody will see again.
        await BrowserScript.DrawAsync(() => _page.EvaluateAsync("() => window.__cuelineCursor.press()"));
    }

    /// <inheritdoc />
    public async Task ReleaseAsync(CancellationToken cancellationToken = default)
    {
        await EnsureAsync();

        // The click this releases is very often the one that navigated. The new document draws its
        // cursor released to begin with, so there is nothing to catch up on.
        await BrowserScript.DrawAsync(() => _page.EvaluateAsync("() => window.__cuelineCursor.release()"));
    }

    private const int MoveAttempts = 3;

    private async Task EnsureAsync()
    {
        if (_injected)
            return;

        _injected = true;

        // Before the cursor script, and on every document the page goes on to load: the script reads
        // it when it draws the ring.
        if (_click is not null)
        {
            var mark = BrowserScripts.ClickMarkSetting(_click);
            await _page.AddInitScriptAsync(mark);
            await BrowserScript.DrawAsync(() => _page.EvaluateAsync(mark));
        }

        await BrowserScript.InjectAsync(_page, BrowserScripts.Cursor);
    }

}

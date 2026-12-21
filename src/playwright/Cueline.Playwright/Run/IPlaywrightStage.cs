using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// Where a story is played out in a browser: the page in front of us, on top of everything a
/// <see cref="IScene"/> already is — the tempo, the cursor, the marks.
/// <para>
/// <b>Page objects are given this, not a page.</b> The difference matters as soon as a story
/// changes identity mid-film — signing out by opening a fresh browser context rather than by
/// clicking through a sign-out menu on camera. That produces a new <see cref="IPage"/>, and every
/// page object holding the old one would then be pointing at a context that no longer exists,
/// failing with "target page, context or browser has been closed" partway through a recording that
/// has already been paid for in speech. Asking the stage each time removes the possibility.
/// </para>
/// </summary>
public interface IPlaywrightStage : IScene
{
    /// <summary>The page as it is right now.</summary>
    IPage Page { get; }

    /// <summary>
    /// How the picture is composed around the action, or <see cref="IPlaywrightLook.Hidden"/> when nobody is
    /// watching. See <see cref="IPlaywrightLook"/>.
    /// </summary>
    IPlaywrightLook Look { get; }

    /// <inheritdoc />
    Task IScene.ReleaseLookAsync(CancellationToken cancellationToken) => Look.ReleaseAsync(cancellationToken);
}

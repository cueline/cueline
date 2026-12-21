using Microsoft.Playwright;

namespace Cueline.Playwright;

/// <summary>
/// The stage a story is handed before there is a browser, standing in for the real one and passing
/// everything through to it once it exists.
/// <para>
/// Needed because a story is read twice over: once with no browser at all, to collect the narration
/// that has to be synthesised before a frame is recorded, and once for real. Both readings run the
/// same <c>Story()</c> body, so anything that body <b>mentions</b> has to be mentionable without
/// a page — and a story that splices in a part of another story mentions the stage by name:
/// </para>
/// <code>
/// Step.OffCamera(SignIn.Steps(Stage)),
/// </code>
/// <para>
/// What this does <b>not</b> do is make the page available early. Asking for the page, the cursor or
/// the look before the browser is open fails exactly as it did before, with the same explanation.
/// The line it draws is the right one: building a page object is harmless, and touching the page is
/// not.
/// </para>
/// <para>
/// It also forwards rather than remembering, which matters once a story opens a second take. The
/// look and the cursor are bound to the page they draw into, and a stand-in that had kept the first
/// ones would go on drawing into a page that had been closed — the very thing page objects are given
/// a stage to avoid.
/// </para>
/// </summary>
internal sealed class PlaywrightUnderstudy(Func<IPlaywrightStage> stage) : SceneUnderstudy<IPlaywrightStage>(stage), IPlaywrightStage
{
    /// <inheritdoc />
    public IPage Page => Real.Page;

    /// <inheritdoc />
    public IPlaywrightLook Look => Real.Look;
}

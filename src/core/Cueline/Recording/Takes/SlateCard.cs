namespace Cueline;

/// <summary>
/// The clapperboard: what ties the run's clock to the video's, the same for every engine.
/// <para>
/// The two do not start together and the gap cannot be worked out from the files afterwards: a
/// recorder begins seconds after it is asked to, and a video's declared duration overstates itself.
/// So a card of a colour no interface contains is held up before the first step, and the renderer
/// finds the last frame showing it. That frame and the moment the card came down are the same
/// instant. Nobody ever sees it: the film begins at the first step, and the card is down before then.
/// </para>
/// </summary>
internal static class SlateCard
{
    /// <summary>
    /// The colour of the card, as CSS: a magenta no interface is. The renderer recognises it by
    /// averaging a whole frame down to one pixel, so anything a real screen averages to would match falsely.
    /// </summary>
    public const string Color = "#ff00ff";

    /// <summary>The same colour as the renderer sees it.</summary>
    public static (byte R, byte G, byte B) Rgb => (0xFF, 0x00, 0xFF);

    /// <summary>
    /// How long a browser holds the card up by default. Generous on purpose: it has to still be up when
    /// the recorder finally starts writing; too short and the render cannot find the card at all.
    /// </summary>
    public static TimeSpan DefaultHold { get; } = TimeSpan.FromSeconds(4);

    /// <summary>
    /// How long a run waits after the card comes down, so no frame of it reaches the film, which begins
    /// at the first step. It costs nothing: everything before the first step is cut away.
    /// </summary>
    public const int SettleAfterMs = 300;

    /// <summary>
    /// Holds the card up in a page, keeps it there, takes it down, and reports the run-clock reading of
    /// the instant it came down — the instant the renderer will find in the picture.
    /// </summary>
    /// <param name="evaluate">Runs one expression in the page, with <c>slate.js</c> in it, and waits for a promise it returns.</param>
    /// <param name="hold">How long to keep it up.</param>
    /// <param name="now">Reads the run clock.</param>
    /// <param name="cancellationToken">Cancels the waits.</param>
    public static async Task<int> ClapInPageAsync(
        Func<string, Task> evaluate, TimeSpan hold, Func<int> now, CancellationToken cancellationToken = default)
    {
        await evaluate($"window.__cuelineSlate.show('{Color}')");
        await evaluate("window.__cuelineSlate.painted()");

        if (hold > TimeSpan.Zero)
            await Task.Delay(hold, cancellationToken);

        await evaluate("window.__cuelineSlate.hide()");

        // Asked for after the card is down and the browser has drawn twice, so the reading is of a
        // moment that is on screen rather than one that has only been requested.
        await evaluate("window.__cuelineSlate.painted()");

        var clapped = now();

        // Read before the pause: the reading is of the card coming down, not of the pause.
        await Task.Delay(SettleAfterMs, cancellationToken);

        return clapped;
    }
}

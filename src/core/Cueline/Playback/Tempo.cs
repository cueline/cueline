namespace Cueline;

/// <summary>
/// How fast things happen on screen — one dial for a whole run.
/// <para>
/// The same story serves two purposes. Recorded, it has to move at human speed, because a viewer
/// needs to keep up with what is happening: typing appears letter by letter, the cursor travels to
/// what it is about to click. Run to <b>set up state</b> — walking through a sign-up so a later
/// story has a company to work in — nobody is watching, and every one of those pauses is time
/// spent for nothing, several hundred times per run.
/// </para>
/// </summary>
public sealed record Tempo
{
    /// <summary>Recording speed: what the viewer is meant to be able to follow.</summary>
    public static Tempo Human { get; } = new();

    /// <summary>
    /// Setting-up speed: no audience, so no waiting. Note what this is <b>not</b>: zero across the
    /// board. See <see cref="TypingDelay"/>.
    /// </summary>
    public static Tempo Fast { get; } = new()
    {
        TypingDelay = TimeSpan.FromMilliseconds(15),
        CursorTravel = TimeSpan.Zero,
        CursorSteps = 1,
        PauseAfterStep = TimeSpan.Zero,
        ScrollDuration = TimeSpan.Zero,
    };

    /// <summary>
    /// The time between keystrokes: 37 milliseconds on camera.
    /// <para>
    /// <b>Never zero, not even in a hurry.</b> Fields that handle their own key events — sign-in
    /// forms are the usual offenders — drop characters when typing arrives with no gap at all, and
    /// the run then sits waiting for a screen that will never load. Fifteen milliseconds is enough
    /// for the browser and still three times faster than recording speed.
    /// </para>
    /// </summary>
    public TimeSpan TypingDelay { get; init; } = TimeSpan.FromMilliseconds(37);

    /// <summary>How long the cursor takes to travel to what it is about to click.</summary>
    public TimeSpan CursorTravel { get; init; } = TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// How many intermediate positions the real mouse is moved through. One is a jump; a dozen is
    /// a movement the page can react to, which matters when hovering is what reveals the thing.
    /// </summary>
    public int CursorSteps { get; init; } = 12;

    /// <summary>A beat after each step, so a change on screen is seen before the next one starts.</summary>
    public TimeSpan PauseAfterStep { get; init; } = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// How long the page takes to travel to something below the fold.
    /// <para>
    /// Zero is not "do not scroll" — it is "arrive at once". Getting the element into the viewport
    /// happens on every run regardless, because a click outside the viewport lands on nothing and
    /// says nothing about it.
    /// </para>
    /// </summary>
    public TimeSpan ScrollDuration { get; init; } = TimeSpan.FromMilliseconds(450);

    /// <summary>Whether anything is being shown to anyone. False for a setting-up run.</summary>
    public bool HasAudience => PauseAfterStep > TimeSpan.Zero || CursorTravel > TimeSpan.Zero;
}

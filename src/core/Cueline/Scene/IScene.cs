namespace Cueline;

/// <summary>
/// Where a story is played out, as far as playing it needs to know: how fast to move, the cursor the
/// viewer follows, and where each step has been on screen.
/// <para>
/// Nothing here says what the story is played on. A browser page is <c>IPlaywrightStage</c> in Cueline; a
/// desktop window is its own stage in Cueline.Desktop. Both are scenes, which is all the steps,
/// the timeline and the takes ever ask for.
/// </para>
/// </summary>
public interface IScene
{
    /// <summary>How fast this run moves. See <see cref="Cueline.Tempo"/>.</summary>
    Tempo Tempo { get; }

    /// <summary>
    /// Moves at setting-up speed for a stretch nobody will ever see, and composes nothing while it
    /// lasts: no spotlight, no deliberate travel to what is about to be clicked, no beat afterwards.
    /// The tempo the run was going at comes back when the returned handle is disposed.
    /// <para>
    /// This is what off-camera work is played at — a sign-in, a company created so that the film can
    /// be about invoicing it. Those stretches are cut out of the finished video, and playing them at
    /// the speed a viewer needs spends real seconds on frames that are thrown away: four hundred
    /// milliseconds of cursor travel and a three-hundred-millisecond beat per step, several dozen
    /// times over.
    /// </para>
    /// <para>
    /// Nesting is allowed and does nothing surprising — the tempo returns once the outermost handle
    /// is disposed, not the innermost.
    /// </para>
    /// </summary>
    IDisposable Hurry();

    /// <summary>The cursor the viewer follows, or <see cref="ICursor.Hidden"/> when nobody is.</summary>
    ICursor Cursor { get; }

    /// <summary>
    /// Where the current step has been on screen. See <see cref="Cueline.Marks"/>.
    /// <para>
    /// Kept on every run, not only on a filmed one: it costs a few numbers in a list, and the
    /// alternative is a story that frames its close-ups differently depending on whether anybody
    /// was watching when it ran.
    /// </para>
    /// </summary>
    Marks Marks { get; }

    /// <summary>
    /// The camera filming this scene: cursor, light, click ring and the marks a close-up is framed
    /// on, for anything that wants them without inheriting a page object. See <see cref="ICamera"/>.
    /// <para>
    /// Answered with a new camera each time unless the scene keeps one — which is harmless, because a
    /// camera holds nothing but the scene. The scenes Cueline makes keep one.
    /// </para>
    /// </summary>
    ICamera Camera => new Camera(this);

    /// <summary>
    /// Lets go of whatever the picture was composed around — a spotlight, a highlight. Called when a
    /// step ends, not when its action does, so a still picture of the step is never caught halfway
    /// through a fade.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task ReleaseLookAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Covers what a step asked to be covered, from now to the end of the story. See
    /// <see cref="Redaction"/>.
    /// <para>
    /// A scene that cannot cover anything says so rather than doing nothing: a film published because
    /// its data was meant to be covered, and was not, is the one failure this exists to prevent.
    /// </para>
    /// </summary>
    /// <param name="redactions">The places to cover.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task RedactAsync(IReadOnlyList<Redaction> redactions, CancellationToken cancellationToken = default)
        => redactions is null || redactions.Count == 0
            ? Task.CompletedTask
            : throw new CuelineException(
                $"This story asks for something to be covered, and {GetType().Name} cannot cover anything. " +
                "Redaction works in browser and desktop stories.");

    /// <summary>
    /// Brings every cover up to date before a picture is taken — a still for the guide, an inset — so
    /// that an element drawn a moment ago is covered in the picture too. Nothing to do when nothing is
    /// covered.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    Task RefreshRedactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

namespace Cueline.Desktop;

/// <summary>
/// One run of one desktop story: the application, the playing, and what <c>cueline render</c> reads
/// afterwards. See <see cref="StoryRun{TOptions, TStage}"/>.
/// </summary>
public sealed class DesktopRun : StoryRun<DesktopOptions, IDesktopStage>
{
    /// <summary>Whether the story already stopped with the frame guard's message, so closing need not repeat it.</summary>
    private bool _stoppedByGuard;

    /// <summary>Prepares to play this story. Nothing is opened yet.</summary>
    /// <param name="story">The class holding the story.</param>
    /// <param name="options">The default options, used when <see cref="StoryRun{TOptions, TStage}.OpenAsync"/> is given none.</param>
    public DesktopRun(Type story, DesktopOptions? options = null)
        : base(story, options ?? new DesktopOptions(), stage => new DesktopUnderstudy(stage))
    {
    }

    internal override string Opens => "application";

    private protected override string NotOpen =>
        "The application is not open yet. This is reached before the fixture was set up, which " +
        "usually means a desktop object was touched outside an action lambda.";

    private protected override async Task<IStorySession<IDesktopStage>> StartAsync(DesktopOptions asked, CancellationToken cancellationToken)
        => await DesktopSession.StartAsync(
            Core.Resolve(asked, browser: false) with
            {
                FrameGuard = asked.FrameGuard ?? FrameGuards.Parse(Core.Project.Desktop.FrameGuard),
            },
            cancellationToken);

    private protected override bool StoppedBySession(Exception exception)
    {
        if (exception is not FrameGuardStoppedException)
            return false;

        _stoppedByGuard = true;

        return true;
    }

    /// <summary>
    /// When the frame guard stopped the recording, writes nothing and says why — once: a story that already
    /// stopped with the message is not told again, and one that caught it and played on must not pass.
    /// </summary>
    private protected override bool WritesAfter(IStorySession<IDesktopStage> closed)
    {
        if (((DesktopSession)closed).Interruption is not { } why)
            return true;

        var said = _stoppedByGuard;

        _stoppedByGuard = false;

        // The guide's pictures of a stopped frames-only run are thrown away: one may show the window the
        // guard stopped the run for.
        if (Recording.Frames)
            Core.DiscardStills();

        if (!said)
            throw new CuelineException(why);

        return false;
    }
}

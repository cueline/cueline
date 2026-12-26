namespace Cueline;

/// <summary>
/// One run of one story: the browser or the application, the playing, and everything written down
/// afterwards — the same for every engine (<c>PlaywrightRun</c>, <c>SeleniumRun</c>, <c>DesktopRun</c>).
/// <para>
/// Everything a test framework's adapter does, minus the attributes: NUnit calls it from
/// <c>[SetUp]</c>, <c>[Test]</c> and <c>[TearDown]</c>, xUnit from <c>InitializeAsync</c>, a <c>[Fact]</c>
/// and <c>DisposeAsync</c>, MSTest from its own three. Nobody is obliged to use an adapter: a test with a
/// base class of its own holds a run in a field and drives it directly, with the same behaviour.
/// </para>
/// </summary>
/// <typeparam name="TOptions">How the engine's run is set up.</typeparam>
/// <typeparam name="TStage">The engine's stage, handed to page objects.</typeparam>
public abstract class StoryRun<TOptions, TStage> : IAsyncDisposable
    where TOptions : StoryOptions
    where TStage : class, IScene
{
    private readonly TOptions _options;

    private IStorySession<TStage>? _session;

    private StoryRun<TOptions, TStage>? _host;

    /// <summary>Prepares a run of one story. Nothing is opened yet.</summary>
    /// <param name="story">The class the story is read from. Its name decides what it publishes as.</param>
    /// <param name="options">How the run is set up; may be handed to <see cref="OpenAsync"/> instead.</param>
    /// <param name="understudy">The stand-in stage handed out before anything is open.</param>
    private protected StoryRun(Type story, TOptions options, Func<Func<TStage>, TStage> understudy)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(understudy);

        Core = new StoryRunCore(story);
        _options = options;
        Stage = understudy(() => Open.Stage);
    }

    /// <summary>What this story publishes as. Taken from the class name unless it says otherwise.</summary>
    public string Slug => Core.Slug;

    /// <summary>Where this story's working files live — the same folder the command line uses.</summary>
    public string Artifacts => Core.Artifacts;

    /// <summary>
    /// The language being filmed, or the project's first. A story filmed once per language uses it to
    /// open the right address or switch the interface before the first step.
    /// </summary>
    public string Language => Core.Language;

    /// <summary>
    /// Where the story is played out, and what page objects are given. The same object for the whole run,
    /// handed out before anything is open — a story mentions its stage while it is being read — and still
    /// valid after a new take has replaced what is underneath it.
    /// </summary>
    public TStage Stage { get; }

    /// <summary>The camera filming <see cref="Stage"/>, for page objects that take one. Handed out before anything is open, like the stage.</summary>
    public ICamera Camera => Stage.Camera;

    /// <summary>Where each step landed. Available once the story has been played.</summary>
    public Timeline? Timeline { get; private set; }

    /// <summary>
    /// Whether this run plays on another run's browser or application. An episode is not the first thing
    /// there: it should not sign in or set up again, and it should not open a new take, which would take
    /// the page or the window from under the host.
    /// </summary>
    public bool IsEpisode => _host is not null;

    /// <summary>The part every engine's run shares: files, settings, pace.</summary>
    private protected StoryRunCore Core { get; }

    /// <summary>The session the run plays on: its own, or its host's when it is an episode.</summary>
    private protected IStorySession<TStage> Open => _host?.Open ?? _session ?? throw new CuelineException(NotOpen);

    /// <summary>What the run opens, as a story is told it: "browser" or "application".</summary>
    internal abstract string Opens { get; }

    /// <summary>What a story is told when it reaches for the browser or the application before it is open.</summary>
    private protected abstract string NotOpen { get; }

    /// <summary>
    /// Opens the browser or the application, with the project's settings folded into whatever the story
    /// asked for.
    /// </summary>
    /// <param name="options">
    /// How to set the run up, replacing anything given to the constructor. The later of the two moments,
    /// and the one a story should prefer: by now the run can be asked what it is doing, which is what a
    /// per-language film needs before it can name an address.
    /// </param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public async Task OpenAsync(TOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (IsEpisode)
            throw new CuelineException($"An episode plays on its host's {Opens} and opens none of its own.");

        StoryRunCore.RefuseSecondOpen(_session is not null);

        var asked = options ?? _options;

        Core.ClearBefore(asked);

        _session = await StartAsync(asked, cancellationToken);
    }

    /// <summary>Plays the story, against the speech already synthesised for it and the action times already measured.</summary>
    public async Task<Timeline> PlayAsync(IEnumerable<Step> steps, CancellationToken cancellationToken = default)
    {
        var options = Core.PlayOptionsFor(IsEpisode, (step, marks) => Open.TakeStillAsync(step, marks, cancellationToken));

        try
        {
            return Timeline = await Open.PlayAsync(steps, options, cancellationToken);
        }
        catch (Exception ex) when (!StoppedBySession(ex) && StoryRunCore.ReportsFailureOf(ex, IsEpisode))
        {
            // Rethrown as it was: the test still fails.
            await Core.WriteFailureAsync(ex, _session is null ? null : _session.PhotographAsync);

            throw;
        }
    }

    /// <summary>
    /// Starts a new take — a fresh browser with no sign-in, or the application restarted — so the story can
    /// start over without it appearing on camera. Call it from inside <see cref="Step.OffCamera(Func{Task})"/>.
    /// </summary>
    public Task NewTakeAsync(CancellationToken cancellationToken = default) => Open.NewTakeAsync(cancellationToken);

    /// <summary>
    /// Makes this run an episode of another: it opens nothing of its own and plays on the host's browser or
    /// application instead — the same page or window, the same take. For one run that walks through several
    /// stories in a row, or the state a film needs set up before the camera starts. The stories stay as they
    /// are: their page objects ask <see cref="Stage"/> each time, and from now on it answers with the host's.
    /// </summary>
    /// <param name="host">The run this one plays on.</param>
    public void PlayOn(StoryRun<TOptions, TStage> host)
    {
        StoryRunCore.RefuseHost(this, host, run => run._host, opened: _session is not null);

        _host = host;
    }

    /// <summary>
    /// Closes the run as <see cref="CloseAsync"/> does, so a run can be held with <c>await using</c>.
    /// Closing twice is harmless: the second close finds nothing open.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Closes the browser or the application — which is also what finishes the video — and writes down what
    /// the run learned.
    /// </summary>
    /// <param name="cancellationToken">Checked before closing starts; a close once begun is finished.</param>
    public async Task CloseAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_session is not { } closing)
            return;

        // Let go of first: a second close (a framework's teardown after a failed one) must not close again.
        _session = null;

        try
        {
            await closing.DisposeAsync();
        }
        catch (Exception ex) when (StoryRunCore.ReportsFailureOf(ex, IsEpisode))
        {
            // A check made as the browser closes (a frame the covers never reached) stops the run here: its
            // reason goes where every failure's does, so the command line can say it. Nothing is left to photograph.
            await Core.WriteFailureAsync(ex, photograph: null);

            throw;
        }

        if (WritesAfter(closing))
        {
            Core.WriteAfter(
                Timeline, closing.Takes, closing.Filmed, closing.RedactedPlaces, closing.UnreadSelectors, closing.MissingControls,
                closing.RedactionWarnings);
        }
    }

    /// <summary>Opens the engine's session with <paramref name="asked"/> and the project's settings.</summary>
    private protected abstract Task<IStorySession<TStage>> StartAsync(TOptions asked, CancellationToken cancellationToken);

    /// <summary>Whether the session stopped the story itself and has already said why: no failure report.</summary>
    private protected virtual bool StoppedBySession(Exception exception) => false;

    /// <summary>Whether the closed session's timeline is written; an engine may say why it is not instead.</summary>
    private protected virtual bool WritesAfter(IStorySession<TStage> closed) => true;
}

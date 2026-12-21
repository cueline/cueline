namespace Cueline;

/// <summary>
/// The short way to write a story: inherit a framework's adapter (<c>PlaywrightStoryTest</c>,
/// <c>SeleniumStoryTest</c>, <c>DesktopStoryTest</c> in their NUnit, xUnit and MSTest packages), describe
/// the steps, and there is nothing else to write. The browser or the application is opened, the
/// recording started and stopped, and the test itself is inherited — so a story that needs nothing
/// unusual is exactly as long as its steps.
/// <para>
/// Everything the nine adapters share lives here; each adapter adds only its framework's attributes.
/// Nobody is obliged to use one: a test with a base class of its own drives a
/// <see cref="StoryRun{TOptions, TStage}"/> directly instead.
/// </para>
/// </summary>
/// <typeparam name="TOptions">How the engine's run is set up.</typeparam>
/// <typeparam name="TStage">The engine's stage, handed to page objects.</typeparam>
public abstract class StoryTest<TOptions, TStage>
    where TOptions : StoryOptions, new()
    where TStage : class, IScene
{
    private readonly StoryTurn _turn;

    /// <summary>
    /// Prepares the run. Nothing is opened here — that waits for the fixture — but the run has to exist
    /// from this moment, because <see cref="Stage"/> is mentioned while the story is being <b>read</b>, on
    /// an instance whose fixture is never set up at all. <see cref="Options"/> is deliberately not read
    /// here: an override may ask the run what it is doing (<see cref="Language"/>), and there is nothing
    /// to ask yet.
    /// </summary>
    /// <param name="run">Makes the engine's run of a story class.</param>
    /// <param name="exclusive">The turn stories of this kind take one at a time, or <c>null</c> when they may run side by side.</param>
    private protected StoryTest(Func<Type, StoryRun<TOptions, TStage>> run, SemaphoreSlim? exclusive = null)
    {
        ArgumentNullException.ThrowIfNull(run);

        Run = run(GetType());
        _turn = new StoryTurn(exclusive);
    }

    /// <summary>
    /// How this run is set up. Override to change where it starts, what it opens or how big the picture is.
    /// Whether anything is recorded is not decided here: filming is asked for by the command line and
    /// nobody else. See <see cref="Recording"/>.
    /// </summary>
    protected virtual TOptions Options => new();

    /// <summary>Where the story is played out, and what page objects are given. Safe to mention while the story is being read.</summary>
    protected TStage Stage => Run.Stage;

    /// <summary>
    /// The camera filming the stage — cursor, light, click ring, close-up marks — for a page object that
    /// takes one in its constructor, or for <c>OnCamera(Camera)</c>. Safe to mention while the story is being read.
    /// </summary>
    protected ICamera Camera => Run.Camera;

    /// <summary>Where each step landed in the video. Available once the story has been played.</summary>
    protected Timeline? Timeline => Run.Timeline;

    /// <summary>What this story publishes as. Taken from the class name unless it says otherwise.</summary>
    protected string Slug => Run.Slug;

    /// <summary>Where this story's working files live — the same folder the command line uses.</summary>
    protected string Artifacts => Run.Artifacts;

    /// <summary>The language being filmed. See <see cref="StoryRun{TOptions, TStage}.Language"/>.</summary>
    protected string Language => Run.Language;

    /// <summary>
    /// Whether this story is being played as an episode of another, on that story's browser or
    /// application. An episode should not sign in again or open a new take. See <see cref="Episode{TStory}"/>.
    /// </summary>
    protected bool IsEpisode => Run.IsEpisode;

    /// <summary>The run behind this story, for the adapter's own additions.</summary>
    private protected StoryRun<TOptions, TStage> Run { get; }

    /// <summary>
    /// The steps, in order, with what is said over each of them. Read once <b>without</b> a browser or
    /// an application before anything is recorded, so that speech can be synthesised first and the picture
    /// can wait for it: everything that touches the screen belongs inside an action lambda.
    /// </summary>
    protected abstract IEnumerable<Step> Story();

    /// <summary>
    /// Anything that has to happen <b>before</b> the browser or the application starts — freeing an
    /// account a previous recording took, resetting a tenant, putting a fixture back. Work that is not
    /// about the screen at all, done with it open, happens on camera or needs a second one.
    /// </summary>
    protected virtual Task BeforeOpenAsync() => Task.CompletedTask;

    /// <summary>
    /// Anything that has to happen once the browser or the application is open, before the first step —
    /// signing in off camera, clearing what a previous run left behind.
    /// </summary>
    protected virtual Task ArrangeAsync() => Task.CompletedTask;

    /// <summary>
    /// Anything that has to happen after the browser or the application is closed and the recording has
    /// stopped — for what the story opened beside it that must not appear on film while it closes. It runs
    /// even when closing failed; when both fail, both failures are reported together.
    /// </summary>
    protected virtual Task AfterCloseAsync() => Task.CompletedTask;

    /// <summary>
    /// Starts a new take — a fresh browser with no sign-in, or the application restarted — so the story can
    /// start over without it appearing on camera. Call it from inside <see cref="Step.OffCamera(Func{Task})"/>.
    /// </summary>
    protected Task NewTakeAsync() => Run.NewTakeAsync();

    /// <summary>
    /// The steps of another story, played on <b>this</b> story's browser or application — for one run that
    /// walks through several stories in a row, or for the state a film needs before the camera starts:
    /// <code>
    /// Step.OffCamera(Episode&lt;NewCompany&gt;(), Episode&lt;NewProject&gt;()),
    /// </code>
    /// <para>
    /// The other story is not changed in any way. Its page objects ask its stage, and its stage now answers
    /// with this one's. What it does before opening and once open (<see cref="BeforeOpenAsync"/>,
    /// <see cref="ArrangeAsync"/>) comes first, as one off-camera step; then its own steps, numbered and
    /// narrated as if they were written here. Its <see cref="Options"/> are not used.
    /// </para>
    /// </summary>
    /// <typeparam name="TStory">The story to play.</typeparam>
    protected IEnumerable<Step> Episode<TStory>()
        where TStory : StoryTest<TOptions, TStage>, new()
    {
        var episode = new TStory();
        episode.Run.PlayOn(Run);

        return StoryTurn.Episode(
            async () =>
            {
                await episode.BeforeOpenAsync();
                await episode.ArrangeAsync();
            },
            episode.Story());
    }

    /// <summary>The test an adapter declares: arrange, then play the story.</summary>
    /// <param name="cancellationToken">The framework's token for the test: a timeout or an abort stops the story.</param>
    private protected async Task PlayStoryAsync(CancellationToken cancellationToken)
    {
        await ArrangeAsync();
        await Run.PlayAsync(Story(), cancellationToken);
    }

    /// <summary>Waits for the turn, runs <see cref="BeforeOpenAsync"/> and opens the run.</summary>
    /// <param name="cancellationToken">The framework's token for the test.</param>
    private protected Task SetUpStoryCoreAsync(CancellationToken cancellationToken)
        => _turn.SetUpAsync(BeforeOpenAsync, () => Run.OpenAsync(Options, cancellationToken));

    /// <summary>
    /// Closes the run — which finishes the video and writes what the renderer needs — then runs
    /// <see cref="AfterCloseAsync"/> and hands the turn on. Not cancelled: a close once begun is finished.
    /// </summary>
    private protected Task TearDownStoryCoreAsync()
        => _turn.TearDownAsync(
            () => Run.CloseAsync(), AfterCloseAsync, $"The {Run.Opens} did not close cleanly, and what runs after it failed as well.");
}

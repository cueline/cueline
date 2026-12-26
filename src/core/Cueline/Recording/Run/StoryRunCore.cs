using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// What every engine's run of one story does the same way: where its files live, which settings and
/// pace it plays with, what it clears before it opens and what it writes when it fails or closes.
/// <para>
/// <c>PlaywrightRun</c>, <c>SeleniumRun</c> and <c>DesktopRun</c> differ in what they open and how they
/// photograph it; everything the command line reads back afterwards goes through here, so the three
/// cannot drift apart.
/// </para>
/// </summary>
internal sealed class StoryRunCore
{
    /// <summary>The language a project films in when it names none.</summary>
    private const string FallbackLanguage = "en";

    private readonly Type _story;

    /// <summary>Prepares the shared part of a run of one story.</summary>
    /// <param name="story">The class the story is read from.</param>
    public StoryRunCore(Type story)
    {
        ArgumentNullException.ThrowIfNull(story);

        _story = story;
    }

    /// <summary>
    /// The pace of a frames-only run: drawn, so the cursor and the light are in the stills where a film
    /// would have them, and quick everywhere a still cannot see — no beat after a step, no travel to
    /// watch, typing as fast as fields bear.
    /// </summary>
    public static Tempo FramesTempo { get; } = Tempo.Fast with { CursorTravel = TimeSpan.FromMilliseconds(1) };

    /// <summary>What this story publishes as. Read once: reading builds every step.</summary>
    public string Slug => field ??= StoryReader.Read(_story).Slug;

    /// <summary>Where this story's working files live — the same folder the command line uses.</summary>
    public string Artifacts => ProjectRoot.ArtifactsFor(Slug, From);

    /// <summary>The language being filmed, or the project's first.</summary>
    public string Language => Recording.Language ?? Project.Languages.FirstOrDefault() ?? FallbackLanguage;

    /// <summary>
    /// The settings this story is recorded with: <c>cueline.json</c> with the story's line and its
    /// <c>[CuelineSetting]</c>s laid over it, as the command line lays them — see <see cref="ProjectRoot.ConfigFor"/>.
    /// Read once per run.
    /// </summary>
    /// <exception cref="CuelineException"><c>cueline.json</c> is wrong; the story author sees Cueline's own exception.</exception>
    public ProjectConfig Project => field ??= ConfigFor(_story);

    /// <summary>Cueline's own folder for this story's video on a filmed run, or <c>null</c> on any other run.</summary>
    public string? VideoDirectory => Recording.DirectoryFor(Slug, From);

    /// <summary>Where a frames-only run's pictures go, or <c>null</c> on any other run.</summary>
    public string? FramesFolder => Recording.FramesFolderFor(Slug, From);

    /// <summary>Where to look for the project: the test's own folder.</summary>
    private static string From => AppContext.BaseDirectory;

    private static ProjectConfig ConfigFor(Type story)
    {
        try
        {
            return ProjectRoot.ConfigFor(story, From);
        }
        catch (ProjectConfigException ex)
        {
            throw new CuelineException(ex.Message, ex);
        }
    }

    /// <summary>
    /// The pace a run plays at. A film or a measuring run moves at the speed a viewer would see, because
    /// that is what it measures; a frames-only run is drawn like a film and hurries through everything a
    /// still does not show; an ordinary test run goes as fast as the application will bear.
    /// </summary>
    /// <param name="asked">The pace the story asked for.</param>
    public static Tempo TempoFor(Tempo asked)
        => Recording.Requested || Recording.Measuring
            ? asked
            : Recording.Frames ? FramesTempo : Tempo.Fast;

    /// <summary>
    /// Refuses a second open of the same run: the first browser or application would be left running
    /// with nobody to close it, and its video would never be finished.
    /// </summary>
    /// <param name="opened">Whether the run already holds a session of its own.</param>
    public static void RefuseSecondOpen(bool opened)
    {
        if (opened)
            throw new CuelineException("This run is already open. Close it before opening it again.");
    }

    /// <summary>
    /// Refuses a host that cannot be one: the run itself, a run that already plays on this one (an
    /// episode chain that loops never reaches a session), or any host once this run has a session of
    /// its own — that session would be left open and the episode would play elsewhere.
    /// </summary>
    /// <param name="run">The run becoming an episode.</param>
    /// <param name="host">The run it is to play on.</param>
    /// <param name="hostOf">The host a run already plays on, or <c>null</c>.</param>
    /// <param name="opened">Whether <paramref name="run"/> already holds a session of its own.</param>
    public static void RefuseHost<TRun>(TRun run, TRun host, Func<TRun, TRun?> hostOf, bool opened)
        where TRun : class
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(hostOf);

        if (ReferenceEquals(host, run))
            throw new CuelineException("A run cannot be an episode of itself.");

        for (var above = hostOf(host); above is not null; above = hostOf(above))
        {
            if (ReferenceEquals(above, run))
                throw new CuelineException("A run cannot be an episode of a run that already plays on it.");
        }

        if (opened)
            throw new CuelineException("A run that has opened on its own cannot become an episode of another.");
    }

    /// <summary>
    /// Clears what an earlier run left that this one must write itself, and the failure it reported —
    /// and the old takes in Cueline's own video folder, which a rerun with fewer takes would leave behind.
    /// A folder the story chose itself is the story's business.
    /// </summary>
    /// <param name="asked">The options the story asked for.</param>
    public void ClearBefore(StoryOptions asked)
    {
        ArgumentNullException.ThrowIfNull(asked);

        if (asked.VideoDirectory is null && VideoDirectory is { } own)
            TakeFiles.Clear(own, "*.webm");

        RunFiles.ClearBefore(Slug, From);
        RunFiles.ClearFailure(Slug, From);
    }

    /// <summary>Throws away the guide's pictures a stopped frames-only run took: one may show what stopped it.</summary>
    public void DiscardStills() => RunFiles.ClearBefore(Slug, From);

    /// <summary>
    /// The options a run opens with: what the story asked for, with the project's settings for everything
    /// it left out, Cueline's own folders and the pace the run is for. One number in one place: the
    /// recording is captured at the project's size and the film is cut to it.
    /// </summary>
    /// <param name="asked">The options the story asked for.</param>
    /// <param name="browser">Whether a browser plays the story: it draws the ring in the brand's accent unless asked; a desktop draws none.</param>
    public TOptions Resolve<TOptions>(TOptions asked, bool browser)
        where TOptions : StoryOptions
    {
        ArgumentNullException.ThrowIfNull(asked);

        var project = Project;

        return (TOptions)((StoryOptions)asked with
        {
            Width = asked.Width ?? project.Capture.RecordedWidth,
            Height = asked.Height ?? project.Capture.RecordedHeight,
            Fps = asked.Fps ?? project.Encoding.Fps,
            Highlight = asked.Highlight ?? Highlights.Parse(project.Look.Highlight),
            Click = asked.Click ?? (browser ? ClickMark.ForBrowser(project.Look.Click, project.Brand) : ClickMark.From(project.Look.Click, project.Brand)),
            Outline = asked.Outline ?? OutlineLook.From(project.Look.Outline, project.Brand),
            Redact = asked.Redact ?? RedactLook.From(project.Look.Redact, project.Brand),
            VideoDirectory = asked.VideoDirectory ?? VideoDirectory,
            FramesFolder = asked.FramesFolder ?? FramesFolder,
            Tempo = TempoFor(asked.Tempo),
        });
    }

    /// <summary>
    /// How the steps are played: the narration and action times found out so far, the project's timing,
    /// and on a frames-only run that is not an episode, a still of each step.
    /// </summary>
    /// <param name="isEpisode">Whether the run plays on another run's browser or application.</param>
    /// <param name="takeStill">Photographs one step for the guide.</param>
    public PlayOptions PlayOptionsFor(bool isEpisode, Func<int, IReadOnlyList<Mark>, Task<StepStill>> takeStill)
    {
        var options = RunFiles.OptionsFor(Artifacts) with { Timing = ActionTimings.Parse(Project.Look.Timing) };

        // A frames-only run photographs each step itself; every other run leaves the stills to the film.
        return Recording.Frames && !isEpisode
            ? options with { TakeStill = takeStill }
            : options;
    }

    /// <summary>
    /// Whether a step's exception is written down as <c>failure.json</c>: on a run the command line asked
    /// for, that is not an episode, and for anything but a cancellation.
    /// </summary>
    public static bool ReportsFailureOf(Exception exception, bool isEpisode)
        => exception is not OperationCanceledException && !isEpisode && RunFiles.ReportsFailure;

    /// <summary>
    /// Writes where the run stopped, for the command line — and an agent behind it — before the test
    /// framework reports the same exception in its own words, with a picture beside it when one can be
    /// taken.
    /// </summary>
    /// <param name="exception">What the story threw.</param>
    /// <param name="photograph">
    /// Photographs the page or the application into the path it is given and says whether it did, or
    /// <c>null</c> when there is nothing left to photograph.
    /// </param>
    public async Task WriteFailureAsync(Exception exception, Func<string, Task<bool>>? photograph)
        => RunFiles.WriteFailure(exception, await FailureScreenshotAsync(photograph), Slug, From);

    /// <summary>Writes what the run learned, once it has closed: the timeline or the measurements, and the covered places.</summary>
    /// <param name="timeline">What was played, or <c>null</c> when nothing was.</param>
    /// <param name="takes">The takes the run was recorded in.</param>
    /// <param name="filmed">Whether anything was recorded.</param>
    /// <param name="redactedPlaces">How many places were covered, or <c>null</c> when nothing was asked to be.</param>
    /// <param name="unread">The selectors the page could not read.</param>
    /// <param name="missing">The desktop controls never found.</param>
    /// <param name="warnings">What the render report has to warn about the covering.</param>
    public void WriteAfter(
        Timeline? timeline, IReadOnlyList<Take> takes, bool filmed, int? redactedPlaces,
        IReadOnlyList<UnreadSelector>? unread = null, IReadOnlyList<UnreadSelector>? missing = null,
        IReadOnlyList<string>? warnings = null)
    {
        RunFiles.WriteAfter(timeline, takes, filmed, Slug, From);
        RunFiles.WriteRedactions(redactedPlaces, Slug, From, unread, missing, warnings);
    }

    /// <summary>
    /// The picture beside <c>failure.json</c>, relative to the run's folder — or <c>null</c> when the run
    /// writes none, nothing is left to photograph, or the photograph could not be taken. Covered places
    /// stay covered: the covers are in the picture already.
    /// </summary>
    private async Task<string?> FailureScreenshotAsync(Func<string, Task<bool>>? photograph)
    {
        if (RunFiles.FailureFolderFor(Slug, From) is not { } folder || photograph is null)
            return null;

        try
        {
            Directory.CreateDirectory(folder);

            return await photograph(Path.Combine(folder, FailureFile.ScreenshotFileName))
                ? FailureFile.ScreenshotFileName
                : null;
        }
#pragma warning disable CA1031 // Do not catch general exception types: the story's own exception is what the run reports.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }
}

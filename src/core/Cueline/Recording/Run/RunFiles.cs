using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// What a run reads before it plays and writes once it has stopped — the same for every engine.
/// <para>
/// A browser run and a desktop run differ in what they open and how they film it, and in nothing
/// else that the renderer can see. Kept here so the two cannot drift: a run that reads narration one
/// way and writes the timeline another would produce films that are quietly out of step.
/// </para>
/// </summary>
internal static class RunFiles
{
    /// <summary>
    /// How long each step's narration and action take, as far as earlier runs found out.
    /// </summary>
    /// <param name="artifacts">The story's working folder.</param>
    public static PlayOptions OptionsFor(string artifacts)
    {
        // Narration is shared by every language, so it is read from the story's own folder — one
        // level up when this run is one language of several. Absent on a story's very first run,
        // which is fine: that film is timed to its actions rather than to its sentences.
        var narration = VoiceFile.TryReadDurations(artifacts, Recording.Language);

        // A measuring run is the thing that produces the action times, so it cannot use them —
        // and it must not wait for a narrator, or it would measure the waiting.
        var actions = Recording.Measuring
            ? null
            : ActionsFile.TryRead(artifacts, ActionsFile.Fingerprint(artifacts));

        // Only a filmed run waits for its narrator. A plain test run has none: left to the durations
        // an earlier render wrote, it would sit through every sentence in silence, and a story that
        // once made a film would turn a test of seconds into one of minutes.
        var filmed = Recording.Requested && !Recording.Measuring;

        return new PlayOptions
        {
            Narration = filmed ? Durations(narration) : null,
            ActionDurations = Durations(actions),

            // Only where the narrator is waited for: a marked word lands at its moment because the
            // step lasts as long as the sentence.
            WordMarks = filmed && narration is not null
                ? VoiceFile.TryReadMarks(artifacts, Recording.Language)?.ToDictionary(step => step.Key, step => (IReadOnlyDictionary<string, TimeSpan>)Durations(step.Value)!)
                : null,
            CaptureInsets = filmed,
        };
    }

    /// <summary>
    /// Writes what the run found out, once recording has stopped: the measurements on a measuring
    /// run, the timeline on a filmed one.
    /// </summary>
    /// <param name="timeline">What was played, or <c>null</c> when nothing was.</param>
    /// <param name="takes">The takes the run was recorded in.</param>
    /// <param name="filmed">Whether anything was recorded.</param>
    /// <param name="slug">The story's identifier.</param>
    /// <param name="from">Where to look for the project, usually the test's own folder.</param>
    public static void WriteAfter(Timeline? timeline, IReadOnlyList<Take> takes, bool filmed, string slug, string from)
    {
        if (timeline is null)
            return;

        var artifacts = ProjectRoot.ArtifactsFor(slug, from);

        // Measurements belong to the story, not to one language of it: the actions are the same
        // whatever is said over them.
        if (Recording.Measuring)
            ActionsFile.Write(timeline, ActionsFile.Fingerprint(artifacts), artifacts);

        // Written here rather than at the end of the story: where the takes were, and how far each
        // one's clock ran ahead of its file, are only knowable once recording has stopped.
        if (filmed)
            TimelineFile.Write(timeline, takes, Recording.FolderFor(slug, from));

        // The guide's pictures, on a run that took them instead of filming.
        if (Recording.Frames)
            StillsFile.Write(timeline, Recording.FolderFor(slug, from));
    }

    /// <summary>
    /// Clears what an earlier run left that this one must put back itself — the guide's pictures and
    /// the count of covered places — so neither is ever reported as this run's.
    /// </summary>
    /// <param name="slug">The story's identifier.</param>
    /// <param name="from">Where to look for the project, usually the test's own folder.</param>
    public static void ClearBefore(string slug, string from)
    {
        if (!Recording.Requested && !Recording.Frames)
            return;

        var folder = Recording.FolderFor(slug, from);

        RedactionsFile.Clear(folder);

        if (Recording.Frames)
            StillsFile.Clear(folder);
    }

    /// <summary>
    /// Whether this run was asked for by the command line — measured, filmed or photographed — and so
    /// leaves <c>failure.json</c> behind when a step fails. A plain test run writes none: its failure
    /// is the test framework's to report, and nobody is waiting for the file.
    /// </summary>
    public static bool ReportsFailure => Recording.Requested || Recording.Frames || Recording.Measuring;

    /// <summary>
    /// The folder this run's <c>failure.json</c> belongs in — the story's, or that language's — or
    /// <c>null</c> on a run that writes none.
    /// </summary>
    /// <param name="slug">The story's identifier.</param>
    /// <param name="from">Where to look for the project, usually the test's own folder.</param>
    public static string? FailureFolderFor(string slug, string from)
        => ReportsFailure ? Recording.FolderFor(slug, from) : null;

    /// <summary>
    /// Removes the failure an earlier run reported, so only this run can report one.
    /// </summary>
    /// <param name="slug">The story's identifier.</param>
    /// <param name="from">Where to look for the project, usually the test's own folder.</param>
    public static void ClearFailure(string slug, string from)
    {
        if (FailureFolderFor(slug, from) is { } folder)
            FailureFile.Clear(folder);
    }

    /// <summary>
    /// Writes where the run stopped (see <see cref="FailureDocument"/>), on a run that reports one.
    /// Never throws: the story's own exception is what the run is about to report, and a second one
    /// from here would hide it.
    /// </summary>
    /// <param name="exception">What the story threw.</param>
    /// <param name="screenshot">The picture of the page, relative to the run's folder, or <c>null</c>.</param>
    /// <param name="slug">The story's identifier.</param>
    /// <param name="from">Where to look for the project, usually the test's own folder.</param>
    public static void WriteFailure(Exception exception, string? screenshot, string slug, string from)
    {
        try
        {
            if (FailureFolderFor(slug, from) is not { } folder)
                return;

            var run = Recording.Measuring ? "measure" : Recording.Requested ? "record" : "frames";

            FailureFile.Write(FailureFile.Describe(exception, slug, Recording.Language, run, screenshot), folder);
        }
        catch (Exception ex)
        {
            // Whatever goes wrong here must not hide the failure being written down: it is rethrown by the caller.
            Console.Error.WriteLine($"cueline: the failure could not be written down: {ex.Message}");
        }
    }

    /// <summary>
    /// Writes how many places the run covered, for the render report — or nothing when it was asked
    /// to cover nothing.
    /// </summary>
    /// <param name="places">The count, or <c>null</c> when nothing was asked to be covered.</param>
    /// <param name="slug">The story's identifier.</param>
    /// <param name="from">Where to look for the project, usually the test's own folder.</param>
    /// <param name="unread">The selectors the page could not read.</param>
    /// <param name="missing">The desktop controls never found.</param>
    /// <param name="warnings">What the render report has to warn about the covering.</param>
    public static void WriteRedactions(
        int? places, string slug, string from, IReadOnlyList<UnreadSelector>? unread = null, IReadOnlyList<UnreadSelector>? missing = null,
        IReadOnlyList<string>? warnings = null)
    {
        if (places is not { } count || (!Recording.Requested && !Recording.Frames))
            return;

        RedactionsFile.Write(count, Recording.FolderFor(slug, from), unread, missing, warnings);
    }

    // The files count whole milliseconds; a run keeps time in TimeSpan.
    private static Dictionary<TKey, TimeSpan>? Durations<TKey>(IReadOnlyDictionary<TKey, int>? milliseconds)
        where TKey : notnull
        => milliseconds?.ToDictionary(time => time.Key, time => TimeSpan.FromMilliseconds(time.Value));
}

namespace Cueline;

/// <summary>
/// An engine's open browser or application, as a <see cref="StoryRun{TOptions, TStage}"/> drives it.
/// </summary>
/// <typeparam name="TStage">The engine's own stage.</typeparam>
internal interface IStorySession<out TStage> : IAsyncDisposable
    where TStage : IScene
{
    /// <summary>Where the story is played; changes underneath on a new take.</summary>
    TStage Stage { get; }

    /// <summary>Every take, in order, once the session has been closed.</summary>
    IReadOnlyList<Take> Takes { get; }

    /// <summary>Whether anything was recorded.</summary>
    bool Filmed { get; }

    /// <summary>How many places were covered over the whole run, or <c>null</c> when nothing was asked to be.</summary>
    int? RedactedPlaces { get; }

    /// <summary>The selectors the page could not read, which therefore covered nothing.</summary>
    IReadOnlyList<Artifacts.UnreadSelector> UnreadSelectors => [];

    /// <summary>The desktop controls asked to be covered and never found.</summary>
    IReadOnlyList<Artifacts.UnreadSelector> MissingControls => [];

    /// <summary>What the render report has to warn about the covering, each in a sentence.</summary>
    IReadOnlyList<string> RedactionWarnings => [];

    /// <summary>Plays a story, with the timeline measured from the moment the recording began.</summary>
    Task<Timeline> PlayAsync(IEnumerable<Step> story, PlayOptions options, CancellationToken cancellationToken);

    /// <summary>Photographs one step for the guide.</summary>
    Task<StepStill> TakeStillAsync(int step, IReadOnlyList<Mark> marks, CancellationToken cancellationToken);

    /// <summary>Closes this take and opens the next.</summary>
    Task NewTakeAsync(CancellationToken cancellationToken);

    /// <summary>The picture beside a failure, into <paramref name="path"/>; whether one could be taken.</summary>
    Task<bool> PhotographAsync(string path);
}

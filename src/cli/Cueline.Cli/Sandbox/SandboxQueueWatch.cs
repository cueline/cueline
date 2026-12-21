namespace Cueline.Cli.Sandbox;

/// <summary>
/// What a queue in one Sandbox has done so far, read off its staging folder on every look: how each
/// story that has ended ended, how long it took, and which one is playing now.
/// </summary>
/// <param name="slugs">The stories, in the order they play.</param>
/// <param name="staging">The staging folder.</param>
/// <param name="now">The clock.</param>
internal sealed class SandboxQueueWatch(IReadOnlyList<string> slugs, string staging, Func<DateTimeOffset> now)
{
    private string? _current;
    private DateTimeOffset _since = now();
    private DateTimeOffset? _lastEnded;

    /// <summary>How each story that has ended ended, by slug.</summary>
    public Dictionary<string, SandboxStoryResult> Results { get; } = new(StringComparer.Ordinal);

    /// <summary>How long each story seen to play took, by slug.</summary>
    public Dictionary<string, TimeSpan> Durations { get; } = new(StringComparer.Ordinal);

    /// <summary>Whether any story has started yet.</summary>
    public bool AnyStarted => Results.Count > 0 || _current is not null;

    /// <summary>Reads every story that has ended since the last look, then which one has started.</summary>
    public void Look()
    {
        foreach (var slug in Waiting())
        {
            if (SandboxStaging.TryReadStory(staging, slug) is not { } ended)
                continue;

            Results[slug] = ended;
            _lastEnded = now();

            if (_current == slug)
            {
                Durations[slug] = now() - _since;
                _current = null;
            }
        }

        if (_current is null && Waiting().FirstOrDefault(s => SandboxStaging.StoryStarted(staging, s)) is { } started)
        {
            _current = started;
            _since = now();
        }
    }

    /// <summary>Reads what the stories not seen to end said, once the Sandbox has finished.</summary>
    public void ReadTheRest()
    {
        foreach (var slug in Waiting())
        {
            if (SandboxStaging.TryReadStory(staging, slug) is { } ended)
                Results[slug] = ended;
        }
    }

    /// <summary>Whether every story has ended, the last one longer than <paramref name="quiet"/> ago.</summary>
    public bool AllEndedLongerThan(TimeSpan quiet)
        => Results.Count == slugs.Count && _lastEnded is { } last && now() - last > quiet;

    /// <summary>
    /// The story that is late: playing longer than <paramref name="perFilm"/> — or, once one has ended,
    /// the next one, not started within it. <c>null</c> when none is.
    /// </summary>
    public string? Late(TimeSpan perFilm)
    {
        if (_current is not null)
            return now() - _since > perFilm ? _current : null;

        return _lastEnded is { } ended && now() - ended > perFilm ? Waiting().FirstOrDefault() : null;
    }

    /// <summary>Records how long <paramref name="late"/> has taken, when it is given up on.</summary>
    public void Overran(string late) => Durations[late] = now() - (_current is null ? _lastEnded!.Value : _since);

    private IEnumerable<string> Waiting() => slugs.Where(s => !Results.ContainsKey(s));
}

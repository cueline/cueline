namespace Cueline.Artifacts;

/// <summary>
/// Writes the recorder's account of a run to the file the renderer cuts from: where each step sits,
/// take by take, and which spans have to come out.
/// <para>
/// Like <see cref="StepsFile"/>, this is generated on every run, lives in the story's working folder
/// (<c>.cueline/cache/work/&lt;slug&gt;</c>), and is nobody's to edit.
/// </para>
/// </summary>
internal static class TimelineFile
{
    /// <summary>Name this file always has, inside the story's own folder.</summary>
    public const string FileName = "timeline.json";

    /// <summary>Writes the file into a story's folder and returns the path it landed at.</summary>
    public static string Write(Timeline timeline, IReadOnlyList<Take> takes, string directory)
    {
        ArgumentNullException.ThrowIfNull(timeline);

        // The pictures insets took during the run go beside the timeline that names them. Emptied
        // first, for the same reason the guide's pictures are: one left over from an earlier run has
        // the right name and the wrong content.
        var insets = Path.Combine(directory, InsetFolder);

        if (Directory.Exists(insets))
        {
            foreach (var old in Directory.EnumerateFiles(insets, "step-*.png"))
                File.Delete(old);
        }

        foreach (var step in timeline.Steps.Where(s => s.Inset is not null))
        {
            Directory.CreateDirectory(insets);
            File.WriteAllBytes(
                Path.Combine(directory, InsetFileFor(step.Number).Replace('/', Path.DirectorySeparatorChar)),
                step.Inset!.Png);
        }

        return Json.Write(Describe(timeline, takes), directory, FileName);
    }

    /// <summary>The folder, beside the timeline, that holds the pictures insets took during the run.</summary>
    public const string InsetFolder = "insets";

    /// <summary>Where one step's inset picture is, relative to the timeline's folder.</summary>
    public static string InsetFileFor(int step) => $"{InsetFolder}/{StepFiles.Named(step, ".png")}";

    /// <summary>Renders the file's contents without touching the disk.</summary>
    public static string ToJson(Timeline timeline, IReadOnlyList<Take> takes)
        => Json.ToText(Describe(timeline, takes));

    /// <summary>
    /// Splits one run into its takes.
    /// <para>
    /// The recorder times everything on a single clock, because it has no business knowing that the
    /// browser was replaced underneath it. Each take, though, is its own file starting at zero, so
    /// every time in it is rebased onto its own beginning here — the one place that knows where the
    /// takes were.
    /// </para>
    /// </summary>
    private static TimelineDocument Describe(Timeline timeline, IReadOnlyList<Take> takes)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(takes);

        var described = new List<TimelineTakeEntry>(takes.Count);

        foreach (var take in takes)
        {
            var steps = timeline.Steps
                .Where(s => s.StartMs >= take.StartedAtMs && s.StartMs < take.ClosedAtMs)
                .Select(s => new TimelineStepEntry(
                    s.Number,
                    s.StartMs - take.StartedAtMs,
                    s.ActionEndMs - take.StartedAtMs,
                    s.EndMs - take.StartedAtMs,

                    // Not rebased: these are places on screen, not moments in time.
                    s.Marks.Count == 0
                        ? null
                        : [.. s.Marks.Select(m => new TimelineMarkEntry(m.X, m.Y, m.Width, m.Height))],
                    s.Inset is { } inset
                        ? new TimelineInsetEntry(
                            InsetFileFor(s.Number),
                            inset.Width,
                            inset.Height,
                            inset.Highlight is { } box
                                ? new TimelineMarkEntry(box.X, box.Y, box.Width, box.Height)
                                : null,
                            Math.Abs(inset.Density - 1) < 0.001 ? null : Math.Round(inset.Density, 3))
                        : null))
                .ToList();

            described.Add(new TimelineTakeEntry(
                N: take.Index,
                Video: take.VideoPath is null ? null : Path.GetFileName(take.VideoPath),
                ClosedAtMs: take.ClosedAtMs - take.StartedAtMs,
                Steps: steps,
                Cuts: Cuts(timeline, take),
                SlateEndedAtMs: take.SlateEndedAtMs is { } clapped
                    ? clapped - take.StartedAtMs
                    : null,

                // Already measured from the take's start: the guard watches one take at a time.
                Intrusions: take.Intrusions is { Count: > 0 } seen
                    ? [.. seen.Select(i => new TimelineIntrusionEntry(i.AtMs, i.Window, i.Process, i.Notification ? true : null))]
                    : null,
                Frames: take.Frames is { } frames
                    ? new TimelineFramesEntry(frames.Fps, frames.Received, frames.Dropped, frames.Repeated, frames.LongestGapMs)
                    : null));
        }

        return new TimelineDocument(Json.FormatVersion, described);
    }

    /// <summary>
    /// The spans to remove from this take, clipped to it.
    /// <para>
    /// A cut can straddle the end of a take: opening a new one is off-camera work, and it begins in
    /// the old take and finishes in the new. Clipping keeps the part that is really in this file,
    /// and the part that is in no file at all — the gap between two recordings — disappears on its
    /// own, because nothing was recorded there to cut.
    /// </para>
    /// </summary>
    private static List<TimelineCutEntry> Cuts(Timeline timeline, Take take)
    {
        var cuts = new List<TimelineCutEntry>();

        foreach (var cut in timeline.Cuts)
        {
            var from = Math.Max(cut.FromMs, take.StartedAtMs);
            var to = Math.Min(cut.ToMs, take.ClosedAtMs);

            if (to > from)
                cuts.Add(new TimelineCutEntry(from - take.StartedAtMs, to - take.StartedAtMs));
        }

        return cuts;
    }
}

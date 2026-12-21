namespace Cueline.Artifacts;

/// <summary>
/// Writes what was read out of a story to the file the renderer picks up.
/// <para>
/// This file exists because the renderer is a separate process: the story is read inside
/// <c>dotnet test</c>, the voice is synthesised by <c>cueline render</c>, and then recording happens
/// back in the test process — two programs, started twice, with prose in several languages to hand
/// between them. It is generated on every run, lives in the story's working folder
/// (<c>.cueline/cache/work/&lt;slug&gt;</c>), and nobody writes or edits it; the format is private to
/// a matching pair of SDK and renderer and may change in any release.
/// </para>
/// <para>
/// <b>There is no hash here.</b> The cache key for speech belongs to whoever produces the speech,
/// computed over the exact text the synthesiser receives — after pronunciation tokens are expanded.
/// Hashing the raw text here would mean that fixing how a brand is pronounced left every cached clip
/// looking current, and the next film would quietly ship yesterday's mispronunciation.
/// </para>
/// </summary>
internal static class StepsFile
{
    /// <summary>Name this file always has, inside the story's own folder.</summary>
    public const string FileName = "steps.json";

    /// <summary>Writes the file into a story's folder and returns the path it landed at.</summary>
    public static string Write(Story story, string directory)
    {
        ArgumentNullException.ThrowIfNull(story);

        return Json.Write(Describe(story), directory, FileName);
    }

    /// <summary>Renders the file's contents without touching the disk.</summary>
    public static string ToJson(Story story)
    {
        ArgumentNullException.ThrowIfNull(story);

        return Json.ToText(Describe(story));
    }

    /// <summary>The file's contents as a document, for a reader in the same process: <c>cueline describe</c>.</summary>
    public static StepsDocument ToDocument(Story story)
    {
        ArgumentNullException.ThrowIfNull(story);

        return Describe(story);
    }

    private static StepsDocument Describe(Story story)
    {
        var titles = new Dictionary<string, string>(StringComparer.Ordinal);

        var descriptions = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var language in story.Languages)
        {
            titles[language] = story.TitleFor(language);

            if (story.DescriptionFor(language) is { } description)
                descriptions[language] = description;
        }

        return new StepsDocument(
            Cueline: Json.FormatVersion,
            Slug: story.Slug,
            Order: story.Order,
            SkipUntilStep: story.SkipUntilStep,
            PerLanguage: story.PerLanguage,
            Languages: story.Languages,
            Titles: titles,
            Steps: [.. story.Steps.Select(Describe)],

            // Absent rather than empty: a story that says nothing about itself should not leave
            // a line saying so in a file people open when a film sounds wrong.
            Meta: story.Meta.Count > 0 ? story.Meta : null,
            Since: story.Since,
            Line: story.Line,
            Settings: story.Settings.Count > 0 ? story.Settings : null,
            Descriptions: descriptions.Count > 0 ? descriptions : null);
    }

    private static StepEntry Describe(StoryStep step) => new(
        N: step.Number,
        Kind: step.Step.Kind switch
        {
            StepKind.Action => "action",
            StepKind.Still => "still",
            StepKind.OffCamera => "offCamera",
            StepKind.Clip => "clip",
            _ => throw new CuelineException($"Unknown step kind '{step.Step.Kind}'."),
        },
        Lines: Describe(step.Step),
        CloseUp: step.Step.ClosesUp ? true : null,

        // Carried to the renderer because it moves the still picture. A hold is the story saying
        // the screen was not finished when the words were, and a picture taken before it is over
        // shows exactly what the hold exists to stop the viewer seeing.
        HoldMs: step.Step.HoldDuration > TimeSpan.Zero ? (int)step.Step.HoldDuration.TotalMilliseconds : null,
        Inset: Describe(step.Step.InsetFrame),
        Clip: step.Step.ClipFile,
        ClipSeconds: step.Step.ClipSeconds,

        // Absent unless asked for: a story whose clips play silent writes the file it always did.
        ClipSound: step.Step.ClipSound ? true : null,

        // Absent unless asked for, like everything else here: a story with no agenda and no release
        // marks writes exactly the file it always did.
        Agenda: step.Step.IsAgenda ? true : null,
        Since: step.Step.SinceVersion,
        Anchor: step.Step.AnchorId);

    /// <summary>
    /// A step's inset as the renderer needs it. Where it goes and how large it is stay absent when
    /// the story did not say, so the project's <c>look.inset</c> decides at the cut — and changing
    /// it there changes every film without touching a story.
    /// </summary>
    private static InsetEntry? Describe(StepInset? inset) => inset is null
        ? null
        : new InsetEntry(
            Source: inset.Source.Kind switch
            {
                InsetSourceKind.Image => "image",
                InsetSourceKind.Video => "video",
                InsetSourceKind.Capture => "capture",
                _ => throw new CuelineException($"Unknown inset source '{inset.Source.Kind}'."),
            },
            File: inset.Source.File,
            Position: inset.Position is { } position ? InsetPositions.Name(position) : null,
            Size: inset.Size,
            Caption: inset.Caption);

    /// <summary>
    /// Languages keep the order they first appeared in the story, and a language the step says
    /// nothing in is left out rather than written as empty. A step that says nothing at all — every
    /// off-camera one, and any action deliberately left silent — carries no <c>lines</c> key.
    /// </summary>
    private static Dictionary<string, LineEntry>? Describe(Step step)
    {
        if (step.Languages.Count == 0)
            return null;

        var lines = new Dictionary<string, LineEntry>(StringComparer.Ordinal);

        foreach (var language in step.Languages)
        {
            var cues = step.CuesFor(language);

            lines[language] = new LineEntry(
                Chapter: step.ChapterFor(language),
                Cues: cues.Count > 0 ? cues : null);
        }

        return lines;
    }
}


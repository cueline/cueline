using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

/// <summary>
/// Writes a film's <see cref="FilmManifest"/> beside it, once everything the cut makes is there: the
/// film, its subtitles, chapters, description, poster, versions for feeds and guide.
/// </summary>
internal static class FilmManifests
{
    /// <summary>Writes the manifest of one cut film and returns where it went.</summary>
    /// <param name="plan">The plan the film was cut by: where each step is in the finished film.</param>
    /// <param name="steps">The story, as it was cut.</param>
    /// <param name="language">The film's language.</param>
    /// <param name="line">The line the story is in, or <c>null</c> for none.</param>
    /// <param name="number">The story's number in its line, or <c>null</c> or empty for none.</param>
    /// <param name="variant">The variant cut, or <c>null</c> for the film itself.</param>
    /// <param name="folder">The folder the film is in.</param>
    /// <param name="name">The film's name without its extension.</param>
    /// <param name="guide">What the film's guide is called, or <c>null</c> when it has none (a variant).</param>
    /// <param name="formats">The versions for feeds that were made.</param>
    /// <param name="narrators">Who reads the film, or none.</param>
    public static string Write(
        FilmPlan plan,
        StepsDocument steps,
        string language,
        string? line,
        string? number,
        string? variant,
        string folder,
        string name,
        GuideFiles? guide,
        IReadOnlyList<SocialFormat> formats,
        IReadOnlyList<VoiceNarrator>? narrators = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(formats);

        string? There(string file) => Present(folder, file);

        var film = $"{name}.mp4";
        var poster = There(Path.GetFileName(Cover.PathFor(Path.Combine(folder, film))));
        var frames = guide?.Frames;
        var framesThere = frames is not null && Directory.Exists(Path.Combine(folder, frames));
        var listed = Steps(plan, steps, language, folder, framesThere ? frames : null);

        string[] subtitles = [.. new[] { name + FilmFile.Subtitles, name + FilmFile.SubRip }.Select(There).OfType<string>()];
        FilmManifestFormat[] versions = [.. formats
            .Select(f => new FilmManifestFormat(f.Name, f.FileFor(name)))
            .Where(f => There(f.File) is not null)];

        var manifest = new FilmManifest(
            FilmManifest.Format,
            steps.Slug,
            language,
            line,
            string.IsNullOrEmpty(number) ? null : number,
            steps.Order,
            variant,
            steps.Titles.GetValueOrDefault(language),
            FilmDescription.Text(steps, language, narrators),
            steps.Meta is { Count: > 0 } meta ? meta : null,
            plan.DurationMs,
            film,
            subtitles.Length > 0 ? subtitles : null,
            There($"{name}{YouTubeChapters.Extension}"),
            There($"{name}{FilmDescription.Extension}"),
            poster,
            versions.Length > 0 ? versions : null,
            guide is null ? null : There(guide.Html) ?? There(guide.Page),
            framesThere ? frames : null,
            listed,
            DateTimeOffset.Now);

        return Json.Write(manifest, folder, FilmManifest.FileFor(name));
    }

    /// <summary>Every numbered step: its chapter, its words, where it starts in the film, and its picture when the guide has one.</summary>
    /// <param name="frames">The guide's pictures folder, or <c>null</c> when there is none beside the film.</param>
    private static List<FilmManifestStep> Steps(FilmPlan plan, StepsDocument steps, string language, string folder, string? frames)
    {
        var listed = new List<FilmManifestStep>();

        foreach (var step in steps.Steps.Where(s => s.N is not null))
        {
            var n = step.N!.Value;
            var said = step.Lines?.GetValueOrDefault(language);

            listed.Add(new FilmManifestStep(
                n,
                string.IsNullOrWhiteSpace(said?.Chapter) ? null : said.Chapter,
                said?.Cues is { Count: > 0 } cues ? cues : null,
                Chapters.StepStart(plan, n),
                frames is null ? null : Present(folder, $"{frames}/{StillsFile.ScreenName(n)}")));
        }

        return listed;
    }

    /// <summary>The file's name when it is in the folder; <c>null</c> otherwise.</summary>
    private static string? Present(string folder, string file) => File.Exists(Path.Combine(folder, file)) ? file : null;
}

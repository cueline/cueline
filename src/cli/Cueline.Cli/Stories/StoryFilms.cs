using System.Text.Json;

using Cueline.Artifacts;

namespace Cueline.Cli;

/// <summary>
/// Finds a story's finished film and guide, wherever <c>"paths.film"</c> put them — for the commands
/// that read a film after the cut (<c>cueline scan</c>, <c>cueline whats-new</c>, the MCP server)
/// rather than make one.
/// <para>
/// The film is looked for under the settings the story was recorded with — its line and its own
/// settings, from its <c>steps.json</c> — and under any number, so finding it needs no count of the
/// line.
/// </para>
/// </summary>
internal static class StoryFilms
{
    /// <summary>
    /// The settings a story's film was made with, as far as what it left behind says: its line and
    /// settings from <c>steps.json</c> laid over <paramref name="project"/>, or <paramref name="project"/>
    /// itself when the story was never recorded.
    /// </summary>
    public static ProjectConfig ConfigOf(string root, ProjectConfig project, ProjectPaths paths, StorySlug slug)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(paths);

        var steps = Path.Combine(paths.WorkFor(slug), StepsFile.FileName);

        if (!File.Exists(steps))
            return project;

        StepsDocument told;

        try
        {
            told = Json.Read<StepsDocument>(steps);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return project;
        }

        return told.Line is null && (told.Settings is null || told.Settings.Count == 0) && project.Lines.Count == 0
            ? project
            : ProjectConfig.LoadFor(root, new ConfigScope(told.Line, told.Settings));
    }

    /// <summary>Where a story's films go, by the settings it was recorded with.</summary>
    public static (ProjectPaths Paths, string? Pattern) PlaceOf(string root, ProjectConfig project, StorySlug slug)
    {
        var config = ConfigOf(root, project, ProjectPaths.For(root, project), slug);

        return (ProjectPaths.For(root, config), config.Paths.Film);
    }

    /// <summary>The story's film in one language — the most recent cut of it — or <c>null</c> when there is none.</summary>
    public static FilmFile? Film(string root, ProjectConfig project, StorySlug slug, Language language)
    {
        var (paths, pattern) = PlaceOf(root, project, slug);

        return FilmFiles.Existing(paths, pattern, slug, language).FirstOrDefault(f => File.Exists(f.Film));
    }

    /// <summary>
    /// The story's guide in one language — its page and the names of its files — or <c>null</c> when
    /// no render wrote one.
    /// </summary>
    public static (FilmFile Film, GuideFiles Files)? Guide(string root, ProjectConfig project, StorySlug slug, Language language)
    {
        var (paths, pattern) = PlaceOf(root, project, slug);

        foreach (var film in FilmFiles.Existing(paths, pattern, slug, language))
        {
            var files = FilmFiles.GuideFor(pattern, film);

            if (File.Exists(Path.Combine(film.Folder, files.Page)))
                return (film, files);
        }

        return null;
    }
}

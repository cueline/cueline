using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

internal static partial class Dressing
{
    /// <summary>And the agenda slates.</summary>
    internal const string AgendaFolder = "agenda";

    /// <summary>
    /// The agenda slate for one language, filmed frame by frame into a video of <paramref name="ms"/>,
    /// so the page's own animation plays in it.
    /// </summary>
    /// <param name="page">A project's own page, or <c>null</c> for the one Cueline ships.</param>
    /// <param name="heading">The heading, in this language.</param>
    /// <param name="items">The chapters, with their lengths.</param>
    /// <param name="title">The film's title.</param>
    /// <param name="language">The film's language.</param>
    /// <param name="name">What to call the files, without extension — the step, or the release.</param>
    /// <param name="into">The story's folder.</param>
    /// <param name="width">The film's width.</param>
    /// <param name="height">The film's height.</param>
    /// <param name="ms">How long the slate stays up.</param>
    /// <param name="fps">The film's rate.</param>
    /// <param name="temporary">A folder for the frames.</param>
    /// <param name="brand">The project's brand; Cueline's own when left out.</param>
    internal static async Task<string> AgendaAsync(
        string? page,
        string heading,
        IReadOnlyList<AgendaItem> items,
        string title,
        string language,
        string name,
        string into,
        int width,
        int height,
        int ms,
        int fps,
        string temporary,
        BrandStyle? brand = null)
    {
        var folder = Path.Combine(into, AgendaFolder);
        var html = (brand ?? BrandStyle.Default).Apply(
            Agenda.Page(page is null ? AgendaTemplate : await File.ReadAllTextAsync(page), heading, items, title, language),
            folder);

        var source = Path.Combine(folder, $"{name}-{language}.html");
        var video = Path.Combine(folder, $"{name}-{language}.mp4");

        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(source, html);

        await Photographer.FilmAsync(Photographer.UrlFor(source), video, width, height, ms, fps, temporary);

        return video;
    }

    /// <summary>The agenda's page as Cueline ships it.</summary>
    internal static string AgendaTemplate => Template("agenda.html");
}

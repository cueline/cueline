using System.Globalization;
using System.Text.RegularExpressions;

using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// Writes the story down: the same instruction as the film, as a page with a picture at every step.
/// <para>
/// This costs one extra pass over a film that already exists, and it answers the thing a video
/// never can. Nobody scrolls a video to check one step, nobody searches one, and no search engine
/// reads one. Documentation also goes stale far more often than anyone re-records a tutorial — so
/// for a good many projects this, and not the film, is the reason to use Cueline at all.
/// </para>
/// <para>
/// The pictures are pulled out of the finished film rather than taken during the run, so they are
/// exactly what the viewer sees — cursor included, with the ring still showing where it clicked.
/// A frames-only render (<c>cueline render --frames-only</c>) has no film: its pictures are taken
/// during the run instead, drawn the same way, and handed over as a <see cref="StillsDocument"/>.
/// </para>
/// </summary>
internal sealed partial class Guide(string command = FfmpegCommands.Ffmpeg, string probe = FfmpegCommands.Ffprobe)
{
    /// <summary>
    /// Folder the still pictures go in, beside the page that uses them — for a film with a folder of
    /// its own; see <see cref="GuideFiles"/>.
    /// </summary>
    public const string FrameFolder = GuideFiles.FramesFolder;

    /// <summary>Name the page always has.</summary>
    public const string FileName = "guide.md";

    /// <summary>Name the same page has as HTML, beside it.</summary>
    public const string HtmlFileName = "guide.html";

    /// <summary>
    /// The project's brand, whose style sheet <c>guide.html</c> carries — or <c>null</c> for the page as
    /// it has always been. See <see cref="Html(FilmPlan, StepsDocument, string, BrandStyle?)"/>.
    /// </summary>
    public BrandStyle? Brand { get; set; }

    /// <summary>
    /// The folder of hand-written appendices added to the end of every guide — or <c>null</c> for
    /// none. See <see cref="GuideAppendix"/>.
    /// </summary>
    public string? AppendixFolder { get; set; }

    /// <summary>
    /// Writes the page and its pictures, and returns where the page landed.
    /// </summary>
    /// <param name="plan">The film's plan, for the moments and the crops.</param>
    /// <param name="steps">The story, for the words.</param>
    /// <param name="filmPath">The finished film, which the pictures are pulled out of.</param>
    /// <param name="language">Which language.</param>
    /// <param name="outputDirectory">Where the page, its HTML twin and its pictures go.</param>
    /// <param name="html">
    /// Whether <c>guide.html</c> is written beside <c>guide.md</c> — on unless the project's
    /// <c>"guide": { "html": false }</c> says otherwise.
    /// </param>
    /// <param name="cancellationToken">Stops the extraction.</param>
    public Task<string> WriteAsync(
        FilmPlan plan,
        StepsDocument steps,
        string filmPath,
        string language,
        string outputDirectory,
        bool html = true,
        CancellationToken cancellationToken = default)
        => WriteAsync(plan, steps, filmPath, language, outputDirectory, html, [], cancellationToken);

    /// <summary>
    /// Writes the page, its pictures and a Markdown export for each documentation site asked for, and
    /// returns where the page landed.
    /// </summary>
    /// <param name="plan">The film's plan, for the moments and the crops.</param>
    /// <param name="steps">The story, for the words.</param>
    /// <param name="filmPath">The finished film, which the pictures are pulled out of.</param>
    /// <param name="language">Which language.</param>
    /// <param name="outputDirectory">Where the page, its HTML twin and its pictures go.</param>
    /// <param name="html">Whether <c>guide.html</c> is written beside <c>guide.md</c>.</param>
    /// <param name="exports">The exports to write: any of <see cref="ExportFlavours"/>.</param>
    /// <param name="cancellationToken">Stops the extraction.</param>
    public Task<string> WriteAsync(
        FilmPlan plan,
        StepsDocument steps,
        string filmPath,
        string language,
        string outputDirectory,
        bool html,
        IReadOnlyList<string> exports,
        CancellationToken cancellationToken = default)
        => WriteAsync(plan, steps, filmPath, language, outputDirectory, html, exports, GuideFiles.Default, cancellationToken);

    /// <summary>
    /// Writes the page, its pictures and a Markdown export for each documentation site asked for,
    /// under the names <paramref name="files"/> gives them, and returns where the page landed. A film
    /// that shares its folder with others names its guide after itself (see <see cref="GuideFiles"/>).
    /// </summary>
    /// <param name="plan">The film's plan, for the moments and the crops.</param>
    /// <param name="steps">The story, for the words.</param>
    /// <param name="filmPath">The finished film, which the pictures are pulled out of.</param>
    /// <param name="language">Which language.</param>
    /// <param name="outputDirectory">Where the page, its HTML twin and its pictures go.</param>
    /// <param name="html">Whether the HTML page is written beside the Markdown one.</param>
    /// <param name="exports">The exports to write: any of <see cref="ExportFlavours"/>.</param>
    /// <param name="files">What the page, its HTML twin, its pictures' folder and its exports are called.</param>
    /// <param name="cancellationToken">Stops the extraction.</param>
    public async Task<string> WriteAsync(
        FilmPlan plan,
        StepsDocument steps,
        string filmPath,
        string language,
        string outputDirectory,
        bool html,
        IReadOnlyList<string> exports,
        GuideFiles files,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(files);

        await ExtractAsync(plan, filmPath, outputDirectory, files.Frames, cancellationToken);

        return WritePages(From(plan, files.Frames), steps, language, outputDirectory, html, exports, files, Brand, AppendixFolder);
    }

    /// <summary>
    /// Writes the page from the stills a frames-only run took — no film, no ffmpeg, no narration — and
    /// returns where the page landed.
    /// <para>
    /// The pictures are copied from the run's folder into the page's own <see cref="FrameFolder"/>,
    /// under the names a film's guide gives them, so a page written this way and one written from a
    /// film are the same files and either can replace the other. Steps the film would cut —
    /// everything up to <c>SkipUntilStep</c> — are left out here too.
    /// </para>
    /// </summary>
    /// <param name="stills">What the run photographed.</param>
    /// <param name="stillsDirectory">The folder <paramref name="stills"/> was read from; its paths are relative to it.</param>
    /// <param name="steps">The story, for the words.</param>
    /// <param name="language">Which language.</param>
    /// <param name="outputDirectory">Where the page, its HTML twin and its pictures go.</param>
    /// <param name="html">Whether <c>guide.html</c> is written beside <c>guide.md</c>.</param>
    /// <param name="exports">The exports to write: any of <see cref="ExportFlavours"/>.</param>
    /// <param name="files">What the page and its pictures are called; <see cref="GuideFiles.Default"/> when left out.</param>
    /// <param name="brand">The project's brand, for <c>guide.html</c>; <c>null</c> for the page as it has always been.</param>
    /// <param name="appendixFolder">The folder of hand-written appendices (see <see cref="GuideAppendix"/>), or <c>null</c> for none.</param>
    public static string WriteFromStills(
        StillsDocument stills,
        string stillsDirectory,
        StepsDocument steps,
        string language,
        string outputDirectory,
        bool html = true,
        IReadOnlyList<string>? exports = null,
        GuideFiles? files = null,
        BrandStyle? brand = null,
        string? appendixFolder = null)
    {
        ArgumentNullException.ThrowIfNull(stills);
        ArgumentNullException.ThrowIfNull(steps);

        files ??= GuideFiles.Default;
        EmptyFrameFolder(outputDirectory, files.Frames);
        var order = new List<GuideStep>();

        foreach (var still in stills.Steps.Where(s => s.N > steps.SkipUntilStep))
        {
            StepPictures? pictures = null;

            if (still.File is { } file)
            {
                pictures = StepPictures.In(files.Frames, still.N, still.Control is not null);

                Copy(stillsDirectory, file, outputDirectory, pictures.Screen);

                if (still.Control is { } control)
                    Copy(stillsDirectory, control, outputDirectory, pictures.Control!);
            }

            order.Add(new GuideStep(still.N, pictures));
        }

        return WritePages(order, steps, language, outputDirectory, html, exports ?? [], files, brand, appendixFolder);
    }

    /// <summary>What stands in a page where a picture was taken out.</summary>
    internal const string RemovedNote = "removed: possible secret";

    /// <summary>
    /// Replaces, in the guide's page, its HTML twin and its exports, every reference to a picture in
    /// <paramref name="removed"/> with <see cref="RemovedNote"/>, so none is left pointing at a deleted file.
    /// </summary>
    internal static void DropPictures(string outputDirectory, GuideFiles files, IEnumerable<string> removed)
    {
        var frames = Path.GetFileName(files.Frames.TrimEnd('/', '\\'));
        var references = removed
            .Select(p => Regex.Escape($"{frames}/{Path.GetFileName(p)}"))
            .ToList();

        if (references.Count == 0)
            return;

        var any = string.Join('|', references);
        var link = new Regex($@"!\[[^\]\n]*\]\((?:[^)\n]*/)?(?:{any})\)|<img\b[^>]*?src=""(?:[^""]*/)?(?:{any})""[^>]*>");

        foreach (var page in PagesOf(outputDirectory, files))
            File.WriteAllText(page, link.Replace(File.ReadAllText(page), $"({RemovedNote})"));
    }

    /// <summary>The guide's page, its HTML twin and its exports, those of them that are there.</summary>
    internal static IEnumerable<string> PagesOf(string outputDirectory, GuideFiles files)
        => new[] { files.Page, files.Html }.Concat(ExportFlavours.Select(files.Export))
            .Select(name => Path.Combine(outputDirectory, name))
            .Where(File.Exists);

    /// <summary>
    /// Where a step can be linked to, the same in guide.html and in every export:
    /// <c>&lt;slug&gt;-&lt;anchor&gt;</c> for a step named with <c>Step.Anchor</c>, and
    /// <c>&lt;slug&gt;-step-&lt;n&gt;</c> otherwise.
    /// <para>
    /// Built from the story's slug and the step's own number or name — never from its place on the
    /// page, which changes with the language (a step silent in one language is not on that page) and
    /// with what a condition skipped. So the same link reaches the same step in every language and
    /// after every render, until the story itself is changed.
    /// </para>
    /// </summary>
    public static string Anchor(StepsDocument steps, int n)
    {
        ArgumentNullException.ThrowIfNull(steps);

        var named = steps.Steps.FirstOrDefault(s => s.N == n)?.Anchor;

        return $"{steps.Slug}-{named ?? $"step-{n.ToString(CultureInfo.InvariantCulture)}"}";
    }

    private static string WritePages(
        IReadOnlyList<GuideStep> order,
        StepsDocument steps,
        string language,
        string outputDirectory,
        bool html,
        IReadOnlyList<string> exports,
        GuideFiles files,
        BrandStyle? brand,
        string? appendixFolder)
    {
        var flavours = Flavours(exports);

        // Written by hand and kept outside the guide's folder, so the next render cannot lose it.
        // The slug and the language as the story's steps.json names them.
        var appendix = GuideAppendix.Read(appendixFolder, StorySlug.Parse(steps.Slug), Language.Parse(language));

        var path = TextFile.Write(Path.Combine(outputDirectory, files.Page), WithAppendix(Page(order, steps, language), appendix));
        var htmlPath = Path.Combine(outputDirectory, files.Html);

        if (html)
            File.WriteAllText(htmlPath, Html(order, steps, language, brand, outputDirectory, appendix));
        else if (File.Exists(htmlPath))
            File.Delete(htmlPath);

        // An export not asked for this time goes, like guide.html turned off: left behind, it would be
        // published with pictures that no longer match it.
        foreach (var flavour in ExportFlavours)
        {
            var exportPath = Path.Combine(outputDirectory, files.Export(flavour));

            if (flavours.Contains(flavour))
                File.WriteAllText(exportPath, WithAppendix(Export(flavour, order, steps, language), appendix));
            else if (File.Exists(exportPath))
                File.Delete(exportPath);
        }

        return path;
    }

    /// <summary>A Markdown page with the appendix after it, a blank line between them.</summary>
    private static string WithAppendix(string page, string? appendix)
        => appendix is null ? page : $"{page.TrimEnd('\n')}\n\n{appendix}\n";
}

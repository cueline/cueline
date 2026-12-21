using Cueline.Artifacts;
using Cueline.Playwright;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class Cut
{
    /// <summary>
    /// The clip files for one language's film: the story's own, and every agenda slate drawn for this
    /// language from the plan — which chapters follow it, and how long each lasts.
    /// </summary>
    private static async Task<Dictionary<int, string>> AgendasAsync(
        FilmPlan plan,
        StepsDocument steps,
        ProjectConfig config,
        string language,
        string folder,
        ProjectPaths paths,
        IReadOnlyDictionary<int, string> clipFiles,
        BrandStyle brand)
    {
        var files = new Dictionary<int, string>(clipFiles);
        var end = plan.DurationMs - (plan.TrailMs ?? 0);
        var look = config.Look.Agenda;

        foreach (var segment in plan.Segments.Where(s => s.Clip == FilmPlan.AgendaClip && s.ClipStep is not null))
        {
            var n = segment.ClipStep!.Value;
            var items = Agenda.For(plan, steps, language, n, end);

            Console.WriteLine($"agenda {language,-5} step {n,-3} {items.Count} chapter(s) ({segment.DurationMs / 1000.0:0.#} s)");

            // The story had chapters after it when it was read, but a condition or SkipUntilStep can
            // still keep every one of them out of the film.
            if (items.Count == 0)
                Console.Error.WriteLine(
                    $"WARNING: the agenda of step {n} lists nothing in the {language} film of '{steps.Slug}': " +
                    "every chapter after it was left out of the film (a condition, or SkipUntilStep).");

            files[n] = await Dressing.AgendaAsync(
                look.Page is null ? null : paths.Resolve(look.Page),
                Agenda.Heading(look.Heading, Agenda.DefaultHeadings, language),
                items,
                steps.Titles.GetValueOrDefault(language, steps.Slug),
                language,
                StepFiles.Stem(n),
                folder,
                config.Capture.Width,
                config.Capture.Height,
                segment.DurationMs,
                config.Encoding.Fps,
                paths.Temporary,
                brand);
        }

        return files;
    }

    /// <summary>
    /// The slate at the end of this language's film, photographed, or <c>null</c> when the project
    /// asks for none.
    /// </summary>
    private static async Task<BumperOptions?> OutroAsync(
        ProjectConfig config,
        StepsDocument steps,
        string language,
        string folder,
        ProjectPaths paths,
        BrandStyle brand,
        string? number)
    {
        if (config.Look.ClosingCard is not { Seconds: > 0 } outro)
            return null;

        var title = steps.Titles.GetValueOrDefault(language, steps.Slug);

        var picture = await Dressing.OutroAsync(
            outro.Page is null ? null : paths.Resolve(outro.Page),
            CardShow(config.Look, opening: false, brand),
            WordsFor(config, steps, number, title, language, Dressing.TextFor(OutroText(outro, language), title, steps.Slug)),
            brand,
            folder,
            config.Capture.Width,
            config.Capture.Height);

        return new BumperOptions(picture, (int)Math.Round(outro.Seconds * 1000), Math.Max(0, outro.FadeMs));
    }

    /// <summary>
    /// How much film comes before the first step and after the last: [opening video] [card] on one
    /// side, [end slate] [closing video] on the other. What the plan is given, so that every subtitle,
    /// chapter, still picture and inset — and the length written into the film for "What's new" — is a
    /// moment of the finished film, dressing included.
    /// </summary>
    internal static (int LeadInMs, int TrailMs) AroundMs(
        DressingVideoOptions? openingVideo, BumperOptions? card, BumperOptions? outro, DressingVideoOptions? closingVideo)
        => ((openingVideo?.Ms ?? 0) + (card?.Ms ?? 0), (outro?.Ms ?? 0) + (closingVideo?.Ms ?? 0));

    /// <summary>
    /// A video of the project's own played before or after the film — <c>look.opening.video</c> or
    /// <c>look.closing.video</c> — found and measured, or <c>null</c> when the project asks for none.
    /// <para>
    /// Measured before the plan is made, because how long it plays is film the plan has to count:
    /// every subtitle, chapter and still picture after it moves by exactly that much.
    /// </para>
    /// </summary>
    /// <param name="named">The video as <c>cueline.json</c> names it: a bare name is looked for in the assets folder.</param>
    /// <param name="what"><c>opening</c> or <c>closing</c>, for a message.</param>
    /// <param name="paths">The project's folders.</param>
    /// <param name="cancellationToken">Stops the measuring.</param>
    internal static async Task<DressingVideoOptions?> DressingVideoAsync(
        string? named, string what, ProjectPaths paths, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(named))
            return null;

        var file = paths.Asset(named);

        if (!File.Exists(file))
            throw new RenderException(
                $"The {what} video '{file}' named by \"look.{what}.video\" is not there. A bare name is looked for " +
                "in the project's assets folder (.cueline/assets unless \"paths.assets\" says otherwise).");

        var probe = new FilmProbe();
        var ms = await probe.MeasureAsync(file, cancellationToken);

        if (ms <= 0)
            throw new RenderException(
                $"The {what} video '{file}' named by \"look.{what}.video\" lasts no time at all, as ffprobe reads it. " +
                "Name a video that plays — any format ffmpeg reads.");

        return new DressingVideoOptions(file, ms, await probe.HasAudioAsync(file, cancellationToken));
    }

    /// <summary>The end slate's line in one language: the project's own, else Cueline's.</summary>
    internal static string OutroText(OutroEntry outro, string language)
        => Agenda.Heading(outro.Text, DefaultOutroText, language);

    /// <summary>What the end slate says when the project does not say.</summary>
    internal static readonly IReadOnlyDictionary<string, string> DefaultOutroText = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["en"] = "Made with Cueline",
        ["pl"] = "Zrobione w Cueline",
    };

    /// <summary>The caption of every inset that has one, photographed at that inset's width.</summary>
    private static async Task<Dictionary<int, string>> CaptionsAsync(
        StepsDocument steps,
        ProjectConfig config,
        InsetLook look,
        string folder)
    {
        var captions = new Dictionary<int, string>();

        foreach (var step in steps.Steps.Where(s => s.N is not null && s.Inset?.Caption is not null))
        {
            // The same width the cut makes the picture, from the same function, so the two meet edge to edge.
            var width = look.ContentBox(
                config.Capture.Width, config.Capture.Height, step.Inset!.Size ?? look.Size, step.Inset.Position ?? look.Position).Width;

            captions[step.N!.Value] = await Dressing.CaptionAsync(
                step.Inset.Caption!, look.Border, step.N.Value, folder, width);
        }

        return captions;
    }

    /// <summary>
    /// The file an inset shows: the picture taken during the run, beside the timeline that names it,
    /// or a file the story named, found among the project's assets.
    /// </summary>
    /// <summary>
    /// Where an inset's picture is: the one taken during the run, or the file the story named — with
    /// <c>{lang}</c> in its name the language being cut, like a clip's (<see cref="LanguageClipsAsync"/>).
    /// </summary>
    internal static string InsetFile(PlacedInset placed, string run, ProjectPaths paths, string language)
        => placed.Captured is { } captured
            ? Path.Combine(run, captured.File.Replace('/', Path.DirectorySeparatorChar))
            : paths.Asset((placed.Inset.File
                ?? throw new RenderException($"The inset of step {placed.N} names no file. This is a bug in Cueline."))
                .Replace(CutClips.LanguagePlaceholder, language, StringComparison.Ordinal));

    /// <summary>
    /// The card at the head of this language's film, photographed, or <c>null</c> when the project
    /// asks for none.
    /// <para>
    /// The title is the one the story declares, else its first chapter, else its slug (see
    /// <see cref="Cueline.Story.TitleFor"/>); a language the story does not speak has none, and gets no card
    /// rather than a blank one.
    /// </para>
    /// </summary>
    private static async Task<BumperOptions?> CardAsync(
        ProjectConfig config,
        StepsDocument steps,
        string language,
        string folder,
        ProjectPaths paths,
        BrandStyle brand,
        string? number)
    {
        if (config.Look.OpeningCard is not { Seconds: > 0 } bumper)
            return null;

        if (!steps.Titles.TryGetValue(language, out var title) || string.IsNullOrWhiteSpace(title))
            return null;

        // The card's own text in this language, else the English one, else none.
        var text = bumper.Text.GetValueOrDefault(language) is { Length: > 0 } own ? own : bumper.Text.GetValueOrDefault("en");

        var picture = await Dressing.BumperAsync(
            bumper.Page is null ? null : paths.Resolve(bumper.Page),
            CardShow(config.Look, opening: true, brand),
            WordsFor(config, steps, number, title, language, Dressing.TextFor(text, title, steps.Slug)),
            brand,
            folder,
            config.Capture.Width,
            config.Capture.Height);

        return new BumperOptions(picture, (int)Math.Round(bumper.Seconds * 1000));
    }

    /// <summary>
    /// The fields of the title card (<paramref name="opening"/>) or of the end slate that Cueline
    /// composes from the brand, checked — or <c>null</c> for the card Cueline has always drawn, which
    /// is what a project gets that says nothing in <c>"show"</c> and declares no <c>"brand"</c>, and
    /// for a card drawn from the project's own <c>"page"</c>.
    /// </summary>
    internal static IReadOnlyList<string>? CardShow(LookEntry look, bool opening, BrandStyle brand)
    {
        var (show, page, defaults, key) = opening
            ? (look.OpeningCard?.Show, look.OpeningCard?.Page, CardFields.OpeningDefault,
               look.Opening is { CardGiven: true } ? "look.opening.card.show" : "look.bumper.show")
            : (look.ClosingCard?.Show, look.ClosingCard?.Page, CardFields.ClosingDefault,
               look.Closing is { CardGiven: true } ? "look.closing.card.show" : "look.outro.show");

        // Checked even when a page is given, so a misspelt field is found before it matters.
        var fields = CardFields.Check(show, defaults, key);

        return page is not null || (show is null && !brand.IsDeclared) ? null : fields;
    }

    /// <summary>What a card says in one language: the title, the story's number and line, and its text.</summary>
    internal static Dressing.CardWords WordsFor(ProjectConfig config, StepsDocument steps, string? number, string title, string language, string? text)
        => new(
            title,
            steps.Slug,
            language,
            number ?? string.Empty,
            FilmLines.Resolve(config, steps.Line),
            text);

    /// <summary>
    /// The mark to lay over every frame, with its picture found relative to the project.
    /// <para>
    /// Relative to the project rather than to the working directory, for the same reason the speech
    /// cache is: the same command typed from one folder up has to mean the same thing, and a path
    /// that quietly resolves to nothing would produce films with no mark and no complaint.
    /// </para>
    /// </summary>
    private static async Task<WatermarkOptions?> WatermarkAsync(
        ProjectConfig config,
        StepsDocument steps,
        string language,
        string folder,
        ProjectPaths paths,
        BrandStyle brand)
    {
        if (config.Look.Watermark is not { } entry)
            return null;

        // Before anything is photographed: a position nobody can place is a mistake to say now.
        Cueline.Render.WatermarkPositions.Parse(entry.Position);

        var picture = paths.Resolve(entry.File);

        // A mark that says something is photographed per language, like the card. A mark that is
        // a logo is the same picture everywhere and is used as it is. Both, and the picture wins:
        // it is the more specific thing to have asked for.
        if (string.IsNullOrWhiteSpace(entry.File))
        {
            var notice = entry.Notice.GetValueOrDefault(language);

            if (entry.Page is null && string.IsNullOrWhiteSpace(notice))
                return null;

            picture = await Dressing.WatermarkAsync(
                entry.Page is null ? null : paths.Resolve(entry.Page),
                steps.Titles.GetValueOrDefault(language, steps.Slug),
                notice,
                language,
                folder,
                config.Capture.Width,
                config.Capture.Height,
                brand,
                Dressing.WatermarkStyle(entry));
        }

        return new WatermarkOptions(
            picture, entry.Position, entry.Opacity, entry.HeightPercent, entry.MarginPx, entry.Dodge);
    }
}

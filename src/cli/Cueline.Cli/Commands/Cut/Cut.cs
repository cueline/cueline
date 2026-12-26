using Cueline.Artifacts;
using Cueline.Playwright;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// Cuts the film — the last of the four things that make one, and the first that produces something
/// anybody else can watch.
/// </summary>
internal static partial class Cut
{
    /// <summary>
    /// Cuts the film, with its guide exported for each documentation site asked for and the versions
    /// for feeds that <paramref name="formats"/> (or <c>"encoding.formats"</c>) asks for.
    /// </summary>
    /// <param name="assemblyPath">The built test assembly.</param>
    /// <param name="slug">The story.</param>
    /// <param name="language">One language instead of every one.</param>
    /// <param name="exports">Documentation sites to export the guide for.</param>
    /// <param name="formats">The versions for feeds, overriding <c>"encoding.formats"</c>.</param>
    /// <param name="variant">The variant to cut (<c>"variants"</c> in cueline.json), or <c>null</c> for the film itself.</param>
    /// <param name="strict">A film that does not run smoothly fails instead of being kept with a warning: <c>--strict</c>.</param>
    public static async Task<int> RunAsync(
        string assemblyPath, string slug, Language? language, IReadOnlyList<string> exports, string? formats = null, string? variant = null,
        bool strict = false)
    {
        // Checked before the cut, which is the long part.
        var flavours = Guide.Flavours(exports);

        await CutAsync(Workspace.For(assemblyPath), slug, language, flavours, formats, variant, strict);

        return 0;
    }

    /// <summary>
    /// The versions to make beside the film: what <c>--formats</c> says when it is given, and
    /// <c>"encoding.formats"</c> otherwise. Read before anything is cut, so a misspelt name stops the
    /// run at once rather than after the film's own encode.
    /// </summary>
    internal static IReadOnlyList<SocialFormat> FormatsFor(ProjectConfig config, string? option)
        => option is null
            ? SocialFormat.Parse(config.Encoding.Formats, "\"encoding.formats\" in cueline.json")
            : SocialFormat.ParseOption(option);

    /// <summary>Cuts one film per language, from one recording.</summary>
    internal static Task CutAsync(Workspace workspace, string slug, Language? language)
        => CutAsync(workspace, slug, language, []);

    /// <summary>
    /// Cuts one film per language, with the guide exported for each documentation site asked for and
    /// the versions for feeds that <paramref name="formatOption"/> (or <c>"encoding.formats"</c>) asks for.
    /// With <paramref name="strict"/>, a film that does not run smoothly fails (<c>--strict</c>);
    /// <paramref name="cancel"/> stops the encodes and the checks.
    /// </summary>
    internal static async Task CutAsync(
        Workspace workspace, string slug, Language? language, IReadOnlyList<string> exports, string? formatOption = null,
        string? variant = null, bool strict = false, CancellationToken cancel = default)
    {
        // The slug as the command line, the queue or the MCP server gave it, and the languages as the
        // story's steps.json names them: checked once here, for everything the cut names after them.
        var story = await PrepareAsync(workspace, StorySlug.Parse(slug), exports, formatOption, variant, strict, cancel);

        foreach (var spoken in language is { } only ? [only] : story.Steps.Languages.Select(Language.Parse))
            await CutLanguageAsync(story, spoken, cancel);

        // The page that lists every film, when the project asks for one.
        FilmIndex.AfterFilms(workspace.Root, Console.Out);
    }

    /// <summary>
    /// Everything about a story's cut that is the same in every language, read before anything is cut:
    /// a misspelt colour, pattern or format, or a missing picture, stops the run at once rather than
    /// after a long encode — and is made once per story, not once per language.
    /// </summary>
    private static async Task<StoryCut> PrepareAsync(
        Workspace workspace, StorySlug slug, IReadOnlyList<string> exports, string? formatOption, string? variant, bool strict,
        CancellationToken cancel)
    {
        var folder = workspace.ArtifactsFor(slug);
        var told = StepsReader.Check(Read<StepsDocument>(folder, StepsFile.FileName, slug, "cueline speak"), Path.Combine(folder, StepsFile.FileName));

        // The story's own film: its line, its settings and the variant laid over cueline.json.
        var config = workspace.ConfigFor(told, variant);
        CheckVariantName(variant);
        var formats = FormatsFor(config, formatOption);

        // Where the films go and what they are called: a pattern that cannot name films stops the run
        // now, and the line is counted once, not once per language.
        var films = ProjectPaths.For(workspace.Root, config);

        if (config.Paths.Film is { } pattern)
            FilmFiles.Check(pattern);

        // Where the film itself goes: a variant cut into the same place takes the variant's name after
        // the film's, and one its own settings move elsewhere keeps the film's name there.
        var main = variant is null ? config : workspace.ConfigFor(told, variant: null);
        var number = await workspace.NumberForAsync(slug, config);

        // Everything the film is dressed with is found where the story's own settings say: a line
        // may move the assets.
        var brand = BrandStyle.From(config.Brand, films);
        var (position, stories) = await PlaceInLineAsync(workspace, slug, config, number, brand, films);

        // Everything cut from here on is read, not heard: subtitles, chapters, the guide and the
        // title card show the brand as it is spelled. The narration was already made from the raw
        // text by 'cueline speak', and its cache keys stay with that.
        var steps = new Pronunciation(config.ForRendering(workspace.Root).Pronounce).Write(told);
        var secretScan = Scan.Mode(config.Encoding.SecretScan.Mode);

        // A misspelt pattern stops the run now, not after the first film is cut.
        global::Cueline.Render.Scan.SecretScan.Compile(config.Encoding.SecretScan.Allow);

        // A clip and a caption are the same in every language, so they too are made once.
        var guide = new Guide { Brand = brand, AppendixFolder = Path.Combine(films.Assets, GuideAppendix.FolderName) };
        var insetLook = InsetLook.From(config.Look.Inset, config.Brand);
        _ = CardShow(config.Look, opening: true, brand);
        _ = CardShow(config.Look, opening: false, brand);
        var (clipFiles, clipLengths) = await CutClips.ClipsAsync(steps, config, folder, films, cancel);
        var captions = await CaptionsAsync(steps, config, insetLook, folder);

        // The project's own videos before and after the film: found and measured once, like a clip —
        // the same in every language.
        var openingVideo = await DressingVideoAsync(config.Look.Opening?.Video, "opening", films, cancel);
        var closingVideo = await DressingVideoAsync(config.Look.Closing?.Video, "closing", films, cancel);

        if (formats.Count > 0)
            await SocialCut.RequireSubtitlesAsync(cancellationToken: cancel);

        return new StoryCut(
            workspace, slug, variant, strict, exports, folder, told, steps, config, main, formats, films,
            ProjectPaths.For(workspace.Root, main), number, brand, position, stories?.Select(s => s.Slug).Where(s => s != slug).ToList(),
            Optional<VoiceDocument>(folder, VoiceFile.FileName), guide, SlateCheckMode(config.Encoding.SlateCheck), secretScan,
            insetLook, clipFiles, clipLengths, captions, MusicFrom(config.Look.Music, films), openingVideo, closingVideo);
    }

    /// <summary>Cuts the film of one language from what <see cref="PrepareAsync"/> read, and everything made beside it.</summary>
    private static async Task CutLanguageAsync(StoryCut story, Language spoken, CancellationToken cancel)
    {
        var (config, steps, films, slug, variant) = (story.Config, story.Steps, story.Films, story.Slug, story.Variant);

        // A story filmed once per language keeps each one's recording and timeline apart.
        var run = steps.PerLanguage ? Path.Combine(story.Folder, spoken) : story.Folder;
        var timeline = Read<TimelineDocument>(run, TimelineFile.FileName, slug, "cueline render");

        foreach (var warning in Intrusions.Warnings(timeline, slug, spoken))
            Console.Error.WriteLine(warning);

        foreach (var warning in LongSentences.Warnings(steps, story.Voice, slug, spoken))
            Console.Error.WriteLine(warning);

        var videos = Recordings(timeline, run, slug);

        ReportFrames(timeline, spoken, Console.Out);

        // Made before the plan, because how long it lasts is how much film comes before the first step
        // — and everything the plan hands out is a moment in the finished film. The end slate too: its
        // length is film the plan has to count.
        var card = await CardAsync(config, steps, spoken, story.Folder, films, story.Brand, story.Position);
        var outro = await OutroAsync(config, steps, spoken, story.Folder, films, story.Brand, story.Position);
        var (leadInMs, trailMs) = AroundMs(story.OpeningVideo, card, outro, story.ClosingVideo);
        var (spokenClips, spokenClipLengths) = await CutClips.LanguageClipsAsync(
            steps, films, spoken, story.ClipFiles, story.ClipLengths, config, story.Folder, cancel);

        var plan = FilmPlan.Build(
            timeline,
            steps,
            story.Voice,
            spoken,
            config.ParagraphPauseMs,
            await ClapsAsync(timeline, videos, slug, cancel),
            leadInMs: leadInMs,
            pictureWidth: config.Capture.RecordedWidth,
            pictureHeight: config.Capture.RecordedHeight,
            clipMs: spokenClipLengths,
            trailMs: trailMs,
            wordByWord: config.Subtitles?.WordByWord ?? false);

        // The creator's choice: left out, the narration is marked. Empty here means no tags and no sentence.
        var narrators = config.MarkAiNarration ?? true ? NarratorsOf(story, plan, spoken) : [];

        var chapters = Chapters.For(plan, steps, spoken);

        // Drawn now and not before: the plan is the first moment every chapter's length is known.
        var languageClips = await AgendasAsync(plan, steps, config, spoken, story.Folder, films, spokenClips, story.Brand);

        if (config.Look.Poster is { } asked)
            Cover.Check(asked.At, plan.DurationMs);

        // Only this film's files go — under its old number too — and its neighbours and its variants
        // stay. A variant goes beside the film, under its own name, and clears nothing but its own files.
        var pattern = config.Paths.Film;
        var place = variant is null
            ? FilmFiles.Clear(films, pattern, slug, spoken, story.Number, story.Workspace.Config.Variants.Keys, story.Others)
            : FilmFiles.For(films, pattern, slug, spoken, story.Number);
        var into = place.Folder;
        var name = VariantName(place, FilmFiles.For(story.MainFilms, story.Main.Paths.Film, slug, spoken, story.Number), variant);

        if (variant is not null)
            ClearVariant(into, name);

        var film = Path.Combine(into, $"{name}.mp4");
        var setAside = Path.Combine(run, $"{name}.rejected.mp4");

        var options = EncodingOptions(config, films.Temporary) with
        {
            Watermark = await WatermarkAsync(config, steps, spoken, story.Folder, films, story.Brand),
            Bumper = card,
            Outro = outro,
            OpeningVideo = story.OpeningVideo,
            ClosingVideo = story.ClosingVideo,
            Chapters = chapters,
            InsetLook = story.InsetLook,
            Insets = [.. (plan.Insets ?? []).Select(placed => InsetLayer.For(
                placed, story.InsetLook, InsetFile(placed, run, films, spoken), story.Captions.GetValueOrDefault(placed.N)))],
            ClipFiles = languageClips,
            ClipSounds = await CutClips.ClipSoundsAsync(steps, spokenClips),
            Music = story.Music,
            Narrators = narrators,
        };

        await new Cutter(options).CutAsync(plan, videos, story.Folder, film, cancel);
        await CheckForSlateAsync(story.SlateCheck, film, setAside, plan, config.Encoding.Fps, slug, cancel);
        await CheckSmoothnessAsync(film, setAside, plan, config.Encoding.Fps, slug, spoken, story.Strict, cancel);

        // Read for secrets as the viewer will see them, before anything is written beside the film: a
        // film set aside gets no subtitles, guide or poster, like one with the clapperboard.
        await Scan.AfterCutAsync(story.SecretScan, config.Encoding.SecretScan, film, setAside, spoken, films.Temporary, Console.Out);

        Subtitles.Write(plan, Path.Combine(into, name + FilmFile.Subtitles));
        Subtitles.WriteSrt(plan, Path.Combine(into, name + FilmFile.SubRip));
        WriteYouTubeChapters(chapters, plan.DurationMs, Path.Combine(into, $"{name}{YouTubeChapters.Extension}"), spoken);
        FilmDescription.Write(steps, spoken, Path.Combine(into, $"{name}{FilmDescription.Extension}"), narrators);

        // Written from the finished film, so its pictures are exactly what the viewer sees. Not for a
        // variant: the guide is the story's, made with the film itself, and a variant's would overwrite it.
        if (variant is null)
            await story.Guide.WriteAsync(
                plan, steps, film, spoken, into, config.Guide.Html, story.Exports, FilmFiles.GuideFor(pattern, place), cancel);

        await ScanBesideAsync(story, plan, spoken, into, name, variant is null ? FilmFiles.GuideFor(pattern, place) : null, film, setAside);

        ReportRedactions(run, spoken);

        if (config.Look.Poster is { } poster)
            Console.WriteLine($"poster {spoken,-5}  {await new Cover().MakeAsync(film, poster.At, cancel)}");

        Console.WriteLine(
            $"film {spoken,-5}  {TimeSpan.FromMilliseconds(plan.DurationMs):mm\\:ss} · " +
            $"{videos.Count} take(s) · {plan.Segments.Count} segment(s) · " +
            $"{plan.Clips.Count} clip(s) · {plan.Frames.Count} frame(s) → {into}");

        // After everything made from the film itself: a version is made from the finished film, and the
        // guide and the poster need not wait for it.
        foreach (var format in story.Formats)
        {
            var version = await new SocialCut(options).MakeAsync(plan, film, format, Path.Combine(into, format.FileFor(name)), cancel);

            Console.WriteLine($"{format.Name,-8} {spoken,-5} {format.Width}x{format.Height} · subtitles burned in → {version}");
        }

        // Last, once everything it lists is there: what the index of films is made from.
        FilmManifests.Write(
            plan, steps, spoken, FilmLines.Resolve(story.Workspace.Config, story.Told.Line), story.Position, variant, into, name,
            variant is null ? FilmFiles.GuideFor(pattern, place) : null, story.Formats, narrators);
    }

    /// <summary>
    /// Who reads this film: none when nothing is said in it, else what <c>voice.json</c> names — or the
    /// language's voice, for narration made before it named them.
    /// </summary>
    private static IReadOnlyList<VoiceNarrator> NarratorsOf(StoryCut story, FilmPlan plan, Language spoken)
    {
        if (plan.Clips.Count == 0)
            return [];

        if (story.Voice?.Languages.GetValueOrDefault(spoken)?.Narrators is { Count: > 0 } named)
            return named;

        return story.Config.ForRendering(story.Workspace.Root).Voices.TryGetValue(spoken, out var choice)
            ? [new VoiceNarrator(choice.Engine, choice.Voice)]
            : [new VoiceNarrator("unknown", story.Voice?.Languages.GetValueOrDefault(spoken)?.Voice ?? "unknown")];
    }

    /// <summary>
    /// Scans what is written beside the film — the subtitles, the description, the chapters and the guide —
    /// as <c>"encoding.secretScan"</c> asks. Under <c>"fail"</c> the film is set aside and the files that
    /// showed something are deleted; one found in the words takes every file that repeats them.
    /// </summary>
    private static async Task ScanBesideAsync(
        StoryCut story, FilmPlan plan, Language spoken, string into, string name, GuideFiles? guide, string film, string setAside)
    {
        var subtitles = Path.Combine(into, name + FilmFile.Subtitles);
        var folder = guide is null ? null : Path.Combine(into, guide.Frames);
        IReadOnlyList<string> pictures = folder is not null && Directory.Exists(folder) ? Directory.GetFiles(folder, "*.png") : [];
        IReadOnlyList<string> pages = guide is null ? [] : [.. Guide.PagesOf(into, guide)];
        string[] beside = [Path.Combine(into, name + FilmDescription.Extension), Path.Combine(into, name + YouTubeChapters.Extension)];

        // The HTML page says what the Markdown one does, and may carry its pictures inside it.
        var written = beside.Where(File.Exists)
            .Concat(pages.Where(p => !p.EndsWith(".html", StringComparison.OrdinalIgnoreCase)))
            .Select(f => (File: f, Lines: (IReadOnlyList<string>)File.ReadAllLines(f)));
        var (files, report) = await Scan.BesideAsync(
            story.SecretScan, story.Config.Encoding.SecretScan,
            [(subtitles, [.. plan.Clips.Select(c => c.Text).Where(t => !string.IsNullOrWhiteSpace(t))]), .. written],
            pictures, spoken);

        if (files.Count == 0)
            return;

        File.Move(film, setAside, overwrite: true);

        var words = files.Except(pictures).Any();
        IEnumerable<string> gone = words
            ? [.. files, subtitles, Path.Combine(into, name + FilmFile.SubRip), .. beside, .. pages]
            : files;

        foreach (var file in gone.Distinct(StringComparer.Ordinal))
            File.Delete(file);

        if (guide is not null)
            Guide.DropPictures(into, guide, files.Intersect(pictures));

        throw new RenderException(
            $"Files beside the film may show secrets: they were deleted and the film was set aside as '{setAside}'." +
            $"{Environment.NewLine}{report}");
    }

    /// <summary>How the project encodes a film, as <c>"capture"</c> and <c>"encoding"</c> say, before anything one film adds.</summary>
    internal static CutOptions EncodingOptions(ProjectConfig config, string temporaryDirectory)
        => new()
        {
            Width = config.Capture.Width,
            Height = config.Capture.Height,
            VideoCodec = config.Encoding.Codec,
            Preset = config.Encoding.Preset,
            Crf = config.Encoding.Crf,
            Fps = config.Encoding.Fps,
            AudioBitrate = config.Encoding.AudioBitrate,
            ExtraArgs = config.Encoding.Args,
            TemporaryDirectory = temporaryDirectory,
        };

    /// <summary>
    /// The number a film shows on its cards and in its manifest: <paramref name="named"/>, the number
    /// its name carries, or — when the name has none and a title card or an end slate is drawn — the
    /// story's place in its line, counted then and only then. The manifest takes the same number as
    /// the cards, so the index never shows a film without the number its own title card shows.
    /// <see cref="PlaceInLineAsync"/> asks it for a project whose tests list the stories, once it knows a
    /// card shows the number.
    /// </summary>
    /// <param name="named">The <c>{number}</c> the film is named with (empty for a story without one), or <c>null</c> when its name has none.</param>
    /// <param name="config">The settings the film is cut with.</param>
    /// <param name="count">Counts the story's place in its line; empty when it has none.</param>
    internal static async Task<string?> ShownNumberAsync(string? named, ProjectConfig config, Func<Task<string>> count)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(count);

        // Counted already for the name: a story without an Order has no number, and is not counted twice.
        if (named is not null)
            return named.Length == 0 ? null : named;

        if (config.Look.OpeningCard is not { Seconds: > 0 } && config.Look.ClosingCard is not { Seconds: > 0 })
            return null;

        var counted = await count();

        return string.IsNullOrEmpty(counted) ? null : counted;
    }

    /// <summary>
    /// The story's place in its line — the number on its cards and in its manifest, the same one the
    /// film is named with — and every story of the project, when they were read to find it.
    /// <para>
    /// A .NET assembly's stories are cheap to read, so there the place is always known. A project whose
    /// tests list the stories pays a listing run — its whole test command — so there they are read only
    /// when the film's name has <c>{number}</c> or a card shows it, and once per command however often
    /// they are asked for (see <see cref="Workspace.StoriesAsync"/>).
    /// </para>
    /// </summary>
    /// <param name="workspace">The project.</param>
    /// <param name="slug">The story.</param>
    /// <param name="config">The settings the story's film is made with.</param>
    /// <param name="number">The number the film is named with, or <c>null</c> when its name has none.</param>
    /// <param name="brand">The project's brand, which decides what a composed card shows.</param>
    /// <param name="paths">The story's folders, where a card's own page is found.</param>
    internal static async Task<(string? Position, IReadOnlyList<StoryEntry>? Stories)> PlaceInLineAsync(
        Workspace workspace, string slug, ProjectConfig config, string? number, BrandStyle brand, ProjectPaths paths)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(config);

        if (!workspace.IsContract)
        {
            var read = await workspace.StoriesAsync();
            var place = number ?? StoryNumbering.Of(slug, read, workspace.Config.Lines);

            return (place.Length == 0 ? null : place, read);
        }

        if (number is null && !ShowsNumber(config.Look, brand, paths))
            return (null, null);

        // A card shows the number, or the name has one (and the stories were listed for it already).
        IReadOnlyList<StoryEntry>? stories = null;
        var shown = await ShownNumberAsync(
            number, config, async () => StoryNumbering.Of(slug, stories = await workspace.StoriesAsync(), workspace.Config.Lines));

        return (shown, stories ?? await workspace.StoriesAsync());
    }

    /// <summary>
    /// Whether a card of the film shows the story's number: a composed card with <c>"number"</c> in
    /// what it shows, or the project's own page with <c>{number}</c> in it.
    /// </summary>
    internal static bool ShowsNumber(LookEntry look, BrandStyle brand, ProjectPaths paths)
    {
        bool Shows(bool opening)
        {
            var (seconds, page) = opening
                ? (look.OpeningCard?.Seconds ?? 0, look.OpeningCard?.Page)
                : (look.ClosingCard?.Seconds ?? 0, look.ClosingCard?.Page);

            if (seconds <= 0)
                return false;

            if (page is not null)
            {
                // A page that is not there is said when the card is drawn, with its name.
                var file = paths.Resolve(page);

                return File.Exists(file) && File.ReadAllText(file).Contains("{number}", StringComparison.Ordinal);
            }

            return CardShow(look, opening, brand)?.Contains(CardFields.Number, StringComparer.Ordinal) == true;
        }

        return Shows(opening: true) || Shows(opening: false);
    }

    /// <summary>
    /// Whether a story has a recording to cut in every language asked for: its steps, and for each
    /// language a timeline with every take it names. What <c>cueline render --variant</c> asks before
    /// deciding not to record again.
    /// </summary>
    internal static bool HasRecording(Workspace workspace, string slug, Language? language)
    {
        var folder = workspace.ArtifactsFor(slug);
        var stepsFile = Path.Combine(folder, StepsFile.FileName);

        if (!File.Exists(stepsFile))
            return false;

        var steps = StepsReader.Check(Json.Read<StepsDocument>(stepsFile), stepsFile);

        foreach (var spoken in language is { } only ? [only.Value] : steps.Languages)
        {
            var run = steps.PerLanguage ? Path.Combine(folder, spoken) : folder;
            var timelineFile = Path.Combine(run, TimelineFile.FileName);

            if (!File.Exists(timelineFile))
                return false;

            var timeline = Json.Read<TimelineDocument>(timelineFile);
            var takes = timeline.Takes.Where(t => t.Video is not null).ToList();

            if (takes.Count == 0 || takes.Any(t => !File.Exists(Path.Combine(run, ContractEnvironment.RecordFolder, t.Video!))))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Says how many places the run covered, when it was asked to cover anything — so a film recorded
    /// on near-real data shows, before anyone publishes it, that its data was hidden and how much of it.
    /// <para>
    /// Nothing at all when nothing was asked to be covered, and a warning when something was and
    /// nothing turned up: a selector that no longer matches is how a renamed field leaks.
    /// </para>
    /// </summary>
    /// <param name="run">The folder the run wrote into.</param>
    /// <param name="language">Which language's film or guide this is about.</param>
    /// <param name="report">Where to say it; the console when left out.</param>
    internal static void ReportRedactions(string run, string language, TextWriter? report = null)
    {
        if (RedactionsFile.Read(run) is not { } redactions)
            return;

        foreach (var missing in redactions.Missing ?? [])
        {
            (report ?? Console.Error).WriteLine(
                $"WARNING: redaction {language}: the control {missing.Selector} ({missing.From}) was never found, so it was NOT covered. " +
                "Check the film before publishing it.");
        }

        foreach (var unread in redactions.Unread ?? [])
        {
            (report ?? Console.Error).WriteLine(
                $"WARNING: redaction {language}: the page cannot read the selector \"{unread.Selector}\" " +
                $"({unread.From}), so it covers nothing. Check how it is written.");
        }

        foreach (var warning in redactions.Warnings ?? [])
            (report ?? Console.Error).WriteLine($"WARNING: redaction {language}: {warning}");

        var places = redactions.Places;

        if (places == 0)
        {
            (report ?? Console.Error).WriteLine(
                $"WARNING: redaction {language}: nothing was covered, though covering was asked for. " +
                "Check that the selectors, patterns and elements named still match the application.");
            return;
        }

        (report ?? Console.Out).WriteLine($"redacted {language,-5}  {places} place(s) covered");
    }

    /// <summary>
    /// The project's <c>look.music</c>, checked before anything is cut, with its file found — or
    /// <c>null</c> when it asks for none.
    /// </summary>
    internal static MusicOptions? MusicFrom(MusicEntry? entry, ProjectPaths paths)
    {
        if (entry is null)
            return null;

        if (string.IsNullOrWhiteSpace(entry.File))
            throw new RenderException(
                "\"look.music\" names no \"file\" in cueline.json. Name the track — a bare name is looked for " +
                "in the assets folder — or take \"music\" out.");

        if (double.IsNaN(entry.Volume) || entry.Volume < 0 || entry.Volume > 1
            || double.IsNaN(entry.DuckTo) || entry.DuckTo < 0 || entry.DuckTo > entry.Volume)
            throw new RenderException(
                $"\"look.music\" has \"volume\": {entry.Volume.ToString(System.Globalization.CultureInfo.InvariantCulture)} and " +
                $"\"duckTo\": {entry.DuckTo.ToString(System.Globalization.CultureInfo.InvariantCulture)} in cueline.json. Both are " +
                "shares of the track's own loudness, from 0 to 1, and the music cannot get louder under the narration " +
                "than between sentences: duckTo is at most volume.");

        if (entry.FadeMs < 0)
            throw new RenderException("\"look.music.fadeMs\" is negative in cueline.json; it is a number of milliseconds, 0 at the least.");

        var file = paths.Asset(entry.File);

        if (!File.Exists(file))
            throw new RenderException(
                $"The music '{file}' named by \"look.music.file\" is not there. A bare name is looked for in the " +
                "project's assets folder (.cueline/assets unless \"paths.assets\" says otherwise).");

        return new MusicOptions(file, entry.Volume, entry.DuckTo, entry.FadeMs);
    }

    /// <summary>
    /// Writes the chapters as lines to paste into a YouTube description, and says where they break
    /// YouTube's rules — a warning, never a failure: the film is fine, it only gets no chapter bar there.
    /// A film with no chapters gets no file.
    /// </summary>
    internal static void WriteYouTubeChapters(
        IReadOnlyList<FilmChapter> chapters, int durationMs, string path, string language, TextWriter? report = null)
    {
        if (chapters.Count == 0)
            return;

        YouTubeChapters.Write(chapters, durationMs, path);

        foreach (var problem in YouTubeChapters.Problems(chapters, durationMs))
            (report ?? Console.Error).WriteLine($"WARNING: chapters {language}: {problem} Written anyway to '{Path.GetFileName(path)}'.");
    }

    /// <summary>
    /// Each take's recording.
    /// <para>
    /// Named by the timeline rather than found by looking, because Playwright names video files
    /// after the page and a story with several takes leaves several of them side by side. Picking
    /// the newest worked only while there was one.
    /// </para>
    /// </summary>
    private static Dictionary<int, string> Recordings(TimelineDocument timeline, string folder, StorySlug slug)
    {
        var recordings = Path.Combine(folder, ContractEnvironment.RecordFolder);
        var videos = new Dictionary<int, string>();

        foreach (var take in timeline.Takes.Where(t => t.Video is not null))
        {
            var path = Path.Combine(recordings, take.Video!);

            if (!File.Exists(path))
                throw new RenderException(
                    $"Take {take.N} of '{slug}' names '{take.Video}', which is not in " +
                    $"'{Path.GetFullPath(recordings)}'. Run 'cueline render' again — a recording and " +
                    "the timeline describing it belong to the same run.");

            videos[take.N] = path;
        }

        if (videos.Count == 0)
            throw new RenderException(
                $"There is no recording for '{slug}' in '{Path.GetFullPath(recordings)}'. " +
                "'cueline render' records one; a plain test run deliberately does not.");

        return videos;
    }

    private static T Read<T>(string folder, string file, string slug, string how)
    {
        var path = Path.Combine(folder, file);

        if (!File.Exists(path))
            throw new RenderException($"'{slug}' has no {file} yet. Run '{how}' first — it is what writes it.");

        return Json.Read<T>(path);
    }

    private static T? Optional<T>(string folder, string file)
        where T : class
    {
        var path = Path.Combine(folder, file);

        return File.Exists(path) ? Json.Read<T>(path) : null;
    }
}

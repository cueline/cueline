using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// Makes a release's "What's new" film: a slate listing what is new, then every story and chapter
/// marked as new in that release, cut out of the films they are already in — once per language.
/// <code>
/// [CuelineStory(Since = "2.4")]                 // a story that is new as a whole
/// Step.Do(...).Chapter("en", "Music").Since("2.4") // one new chapter in an older story
///
/// cueline whats-new bin/Debug/net10.0/Tutorials.dll 2.4
/// </code>
/// <para>
/// From the finished films rather than from a new recording: each story's film was already planned,
/// narrated and checked, and the release notes want exactly what its viewers saw. So the films have to
/// exist — <c>--render</c> makes them first.
/// </para>
/// </summary>
internal static class WhatsNew
{
    /// <inheritdoc cref="WhatsNew"/>
    public static async Task<int> RunAsync(string assemblyPath, string version, Language? language, bool render)
    {
        version = Release(version);

        var workspace = Workspace.For(assemblyPath);
        var parts = Select(workspace.Assembly.Stories().Values.Select(f => f.Story), version);

        return await RunAsync(workspace, parts, version, language, render
            ? slug => Render.RunAsync(assemblyPath, slug, new RenderOptions { Language = language })
            : null);
    }

    /// <summary>
    /// The release's film for a project played through <c>"test.command"</c> — TypeScript, or any other
    /// language: the tests list their stories and describe each, and what is marked as new
    /// (<c>{ since: "2.4" }</c> on a story, <c>.since("2.4")</c> on a step) is read from what they wrote.
    /// </summary>
    /// <param name="from">Where the command was run: the project is found by walking up from here.</param>
    /// <param name="version">The release.</param>
    /// <param name="language">One language instead of every one, or <c>null</c>.</param>
    /// <param name="render">Whether to render the stories first.</param>
    public static async Task<int> RunContractAsync(string from, string version, Language? language, bool render)
    {
        version = Release(version);

        var workspace = Workspace.ForProject(from);
        var (_, described) = await ContractRunner.DescribeAsync(workspace, story: null, Console.Error);

        return await RunAsync(workspace, Select(described, version), version, language, render
            ? slug => Render.RunContractAsync(from, slug, language, silent: false, measure: true, framesOnly: false, exports: [])
            : null);
    }

    private static string Release(string version)
    {
        if (string.IsNullOrWhiteSpace(version))
            throw new RenderException("Say which release: cueline whats-new <assembly> <version>, such as 2.4.");

        version = version.Trim();

        // It names a folder that is emptied before the film is written, so it is a name and nothing else.
        if (!IsRelease(version))
            throw new RenderException(
                $"\"{version}\" is not a release this command can name a folder after. Use letters, digits, dots, " +
                "dashes and underscores — 2.4, 2.4.1, 3.0-beta.");

        return version;
    }

    private static async Task<int> RunAsync(
        Workspace workspace, IReadOnlyList<ReleasePart> parts, string version, Language? language, Func<string, Task<int>>? render)
    {
        if (parts.Count == 0)
            throw new RenderException(workspace.IsContract
                ? $"Nothing is marked as new in {version}. Mark a story with {{ since: \"{version}\" }} in its options, " +
                  $"or the step that opens a new chapter with .since(\"{version}\")."
                : $"Nothing is marked as new in {version}. Mark a story with [CuelineStory(Since = \"{version}\")], " +
                  $"or the step that opens a new chapter with .Since(\"{version}\").");

        Console.WriteLine($"whats-new {version}  {parts.Count} part(s) in {workspace.Root}");

        if (render is not null)
        {
            foreach (var slug in parts.Select(p => p.Story.Slug).Distinct())
                await render(slug);
        }

        // The language is canonical as --lang gave it (pt-BR), as the stories' languages and their films
        // are; lower-casing it here would miss every story told in a language with a region.
        foreach (var spoken in Spoken(workspace.Config.Languages, language))
            await MakeAsync(workspace, parts, version, spoken);

        return 0;
    }

    /// <summary>
    /// The languages a release's film is made in: the one --lang names, or every one the project ships
    /// (cueline.json's, checked when it was read).
    /// </summary>
    internal static IReadOnlyList<Language> Spoken(IReadOnlyList<string> projectLanguages, Language? language)
        => language is { } only ? [only] : [.. projectLanguages.Select(Language.Parse)];

    /// <summary>
    /// What goes into a release's film, in order: stories by their order and then their slug, and within
    /// a story either all of it — when the story is new as a whole — or each new chapter in turn.
    /// </summary>
    internal static IReadOnlyList<ReleasePart> Select(IEnumerable<Story> stories, string version)
        => Select(stories.Select(StepsFile.ToDocument), version);

    /// <inheritdoc cref="Select(IEnumerable{Story}, string)"/>
    internal static IReadOnlyList<ReleasePart> Select(IEnumerable<StepsDocument> stories, string version)
    {
        var parts = new List<ReleasePart>();

        foreach (var story in stories.OrderBy(s => s.Order).ThenBy(s => s.Slug, StringComparer.Ordinal))
        {
            if (Same(story.Since, version))
            {
                parts.Add(new ReleasePart(story, null));
                continue;
            }

            foreach (var step in story.Steps.Where(s => s.N is not null && Same(s.Since, version)))
                parts.Add(new ReleasePart(story, new ReleaseStep(step.N!.Value, step)));
        }

        return parts;
    }

    /// <summary>Whether a release's name is safe as a folder name: no separators, no "..".</summary>
    internal static bool IsRelease(string version)
        => version.Length > 0
            && !version.Contains("..", StringComparison.Ordinal)
            && version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');

    private static bool Same(string? marked, string version)
        => marked is not null && string.Equals(marked.Trim(), version, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The name a release's film is published under: <c>whats-new-2-4</c> for 2.4. A film's files are
    /// told apart by what follows the first <c>.</c> after its name, so the version's dots become hyphens.
    /// </summary>
    internal static string SlugFor(string version) => $"whats-new-{version.Replace('.', '-')}";

    /// <summary>
    /// Where one part lies in its story's finished film: all of it but the end slate, or the stretch its
    /// chapter covers — the film's own chapter of that title — or <c>null</c> when the film has no such
    /// chapter, which happens when the chapter was cut out of it.
    /// </summary>
    /// <param name="chapters">The chapters inside the film, as ffprobe reads them.</param>
    /// <param name="chapterTitle">The chapter's title as the film shows it, or <c>null</c> for the whole film.</param>
    /// <param name="occurrence">
    /// Which chapter of that title it is, counting from 0 in the story's order — for a story with two
    /// chapters of one title, such as two called "Summary".
    /// </param>
    /// <param name="durationMs">How long the film is.</param>
    /// <param name="outroMs">How long its end slate is, which is left out: the release film has its own.</param>
    internal static (int FromMs, int ToMs)? Range(
        IReadOnlyList<(string Title, int StartMs, int EndMs)> chapters, string? chapterTitle, int durationMs, int outroMs, int occurrence = 0)
    {
        var end = Math.Max(1, durationMs - Math.Max(0, outroMs));

        if (chapterTitle is null)
            return (0, end);

        var index = -1;
        var seen = 0;

        for (var i = 0; i < chapters.Count; i++)
        {
            if (string.Equals(chapters[i].Title, chapterTitle, StringComparison.Ordinal) && seen++ == occurrence)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
            return null;

        var from = chapters[index].StartMs;
        var to = Math.Min(index + 1 < chapters.Count ? chapters[index + 1].StartMs : chapters[index].EndMs, end);

        return to > from ? (from, to) : null;
    }

    /// <summary>
    /// How many chapters of the same title come before this part's chapter in its story, in one
    /// language — which of the film's chapters of that title is this one.
    /// </summary>
    internal static int Occurrence(ReleasePart part, string language, Pronunciation written)
    {
        var title = written.Write(part.Step!.ChapterFor(language)!);

        return part.Story.Steps
            .TakeWhile(s => !ReferenceEquals(s, part.Step.Entry))
            .Count(s => ReleaseStep.ChapterOf(s, language) is { } other && written.Write(other) == title);
    }

    private static async Task MakeAsync(Workspace workspace, IReadOnlyList<ReleasePart> parts, string version, Language language)
    {
        var config = workspace.Config;
        var written = new Pronunciation(config.ForRendering(workspace.Root).Pronounce);
        var probe = new FilmProbe();
        var pieces = new List<(string Title, CompilationPiece Piece)>();

        foreach (var part in parts)
        {
            if (await PieceAsync(workspace, part, version, language, written, probe) is { } piece)
                pieces.Add(piece);
        }

        if (pieces.Count == 0)
        {
            Console.Error.WriteLine($"WARNING: nothing new in {version} has a {language} film; no {language} film made.");
            return;
        }

        var slugged = SlugFor(version);
        var work = workspace.ArtifactsFor(slugged);
        var heading = Agenda.Heading(config.Look.Agenda.WhatsNew, Agenda.DefaultWhatsNewHeadings, language)
            .Replace("{version}", version, StringComparison.Ordinal);
        var introMs = (int)Math.Round(Math.Max(0.5, config.Look.Agenda.Seconds) * 1000);
        var brand = BrandStyle.From(config.Brand, workspace.Paths);

        var intro = await Dressing.AgendaAsync(
            config.Look.Agenda.Page is null ? null : workspace.Paths.Resolve(config.Look.Agenda.Page),
            heading,
            [.. pieces.Select(p => new AgendaItem(p.Title, p.Piece.DurationMs))],
            heading,
            language,
            "whats-new",
            work,
            config.Capture.Width,
            config.Capture.Height,
            introMs,
            config.Encoding.Fps,
            workspace.Paths.Temporary,
            brand);

        // The release's film is narrated by whoever narrates the films it is cut from.
        var narrators = new List<VoiceNarrator>();

        foreach (var (_, piece) in pieces)
            narrators.AddRange(await probe.NarratorsAsync(piece.File));

        var joined = new List<CompilationPiece> { new(intro, 0, introMs) };
        joined.AddRange(pieces.Select(p => p.Piece));

        if (await SlateAsync(workspace, heading, slugged, language, work, brand) is { } slate)
            joined.Add(slate);

        var chapters = Chapters(pieces, introMs);

        // Named like every other film, without a number: it is no story's, so it has no place in a line.
        var place = FilmFiles.Clear(workspace.Paths, config.Paths.Film, StorySlug.Parse(slugged), language, number: null);
        var into = place.Folder;
        var name = place.Name;
        var duration = joined.Sum(p => p.DurationMs);

        var film = await new Compilation(Cut.EncodingOptions(config, workspace.Paths.Temporary) with
        {
            Chapters = chapters,
            Narrators = config.MarkAiNarration ?? true ? [.. narrators.Distinct()] : [],
        }).JoinAsync(joined, Path.Combine(into, $"{name}.mp4"));

        await File.WriteAllTextAsync(Path.Combine(into, name + FilmFile.Subtitles), Compilation.Subtitles(joined));
        Cut.WriteYouTubeChapters(chapters, duration, Path.Combine(into, $"{name}{YouTubeChapters.Extension}"), language);

        Console.WriteLine(
            $"film {language,-5}  {TimeSpan.FromMilliseconds(duration):mm\\:ss} · {pieces.Count} part(s) → {film}");
    }

    /// <summary>
    /// One part of the release film: the stretch of its story's film that shows what is new, with its
    /// title — or <c>null</c>, with a warning, when that film says nothing in the language or lacks the chapter.
    /// </summary>
    /// <exception cref="RenderException">The story has no film to cut from.</exception>
    private static async Task<(string Title, CompilationPiece Piece)?> PieceAsync(
        Workspace workspace, ReleasePart part, string version, Language language, Pronunciation written, FilmProbe probe)
    {
        var slug = part.Story.Slug;
        // Wherever "paths.film" put it, under whatever number it was cut with.
        // A story's slug and languages were checked when it was read.
        var source = StoryFilms.Film(workspace.Root, workspace.Config, StorySlug.Parse(slug), language)?.Film
            ?? throw new RenderException(
                $"There is no {language} film of '{slug}' under '{workspace.Paths.Films}', and the {version} film is cut from it. " +
                $"Run '{(workspace.IsContract ? $"cueline render {slug}" : $"cueline render <assembly> {slug}")}' first, or add --render.");

        // A story not told in this language has no film in it, and the release's other languages
        // should not wait on it.
        if (!part.Story.Languages.Contains(language))
        {
            Console.Error.WriteLine($"WARNING: '{slug}' says nothing in '{language}'; left out of the {language} {version} film.");
            return null;
        }

        var chapter = part.Step?.ChapterFor(language);

        if (part.Step is not null && chapter is null)
        {
            Console.Error.WriteLine(
                $"WARNING: step {part.Step.Number} of '{slug}' is new in {version} but opens no chapter in '{language}'; left out of that film.");
            return null;
        }

        var title = written.Write(chapter ?? part.Story.Titles.GetValueOrDefault(language) ?? slug);
        var length = await probe.MeasureAsync(source, CancellationToken.None);

        // The end slate as the film was cut with it, written into the film — not as cueline.json says now.
        var trail = await probe.TrailMsAsync(source);
        var range = Range(
            await probe.ChaptersAsync(source), chapter is null ? null : title, length, trail,
            chapter is null ? 0 : Occurrence(part, language, written));

        if (range is not { } found)
        {
            Console.Error.WriteLine(
                $"WARNING: the {language} film of '{slug}' has no chapter \"{title}\" — cut out of it, or not rendered " +
                "since the chapter was added. Left out; render the story again to bring it in.");
            return null;
        }

        var subtitles = Path.ChangeExtension(source, FilmFile.Subtitles);

        return (title, new CompilationPiece(
            source, found.FromMs, found.ToMs, HasAudio: await probe.HasAudioAsync(source),
            Subtitles: File.Exists(subtitles) ? subtitles : null));
    }

    /// <summary>The closing card, when the project has one; <c>null</c> otherwise.</summary>
    private static async Task<CompilationPiece?> SlateAsync(
        Workspace workspace, string heading, string slugged, string language, string work, BrandStyle brand)
    {
        var config = workspace.Config;

        if (config.Look.ClosingCard is not { Seconds: > 0 } outro)
            return null;

        var slate = await Dressing.OutroAsync(
            outro.Page is null ? null : workspace.Paths.Resolve(outro.Page),
            Cut.CardShow(config.Look, opening: false, brand),
            new Dressing.CardWords(heading, slugged, language, Text: Dressing.TextFor(Cut.OutroText(outro, language), heading, slugged)),
            brand,
            work,
            config.Capture.Width,
            config.Capture.Height);

        return new CompilationPiece(slate, 0, (int)Math.Round(outro.Seconds * 1000), Still: true);
    }

    /// <summary>
    /// A chapter for every part, where it now starts. The slate belongs to the first: a chapter of
    /// its own would last its six seconds, and YouTube refuses a chapter under ten.
    /// </summary>
    internal static List<FilmChapter> Chapters(List<(string Title, CompilationPiece Piece)> pieces, int introMs)
    {
        var chapters = new List<FilmChapter>();
        var at = introMs;

        foreach (var (title, piece) in pieces)
        {
            chapters.Add(new FilmChapter(title, chapters.Count == 0 ? 0 : at));
            at += piece.DurationMs;
        }

        return chapters;
    }
}

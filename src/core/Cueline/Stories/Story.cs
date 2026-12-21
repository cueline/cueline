using System.Collections.ObjectModel;
using System.Globalization;

using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// A story as the pipeline sees it: the list of steps, numbered, plus the few things the story says
/// about itself. Produced by <see cref="StoryReader"/> without opening a browser, because the voice
/// track is synthesised before anything is recorded.
/// </summary>
public sealed record Story
{
    internal Story(
        string slug,
        string? title,
        int order,
        int skipUntilStep,
        bool perLanguage,
        IReadOnlyList<StoryStep> steps,
        IReadOnlyDictionary<string, string>? meta = null,
        string? since = null,
        string? line = null,
        IReadOnlyDictionary<string, string?>? settings = null,
        IReadOnlyDictionary<string, string>? titles = null,
        string? description = null,
        IReadOnlyDictionary<string, string>? descriptions = null)
    {
        Line = line;
        DeclaredTitles = titles ?? ReadOnlyDictionary<string, string>.Empty;
        Description = description;
        DeclaredDescriptions = descriptions ?? ReadOnlyDictionary<string, string>.Empty;
        Settings = settings ?? ReadOnlyDictionary<string, string?>.Empty;
        Slug = slug;
        Title = title;
        Order = order;
        PerLanguage = perLanguage;
        Steps = steps;
        Meta = meta ?? ReadOnlyDictionary<string, string>.Empty;
        Languages = [.. steps.SelectMany(s => s.Step.Languages).Distinct(StringComparer.Ordinal)];

        // A slug names the film's files, and a '.' in it would read as one of their extensions.
        if (StorySlug.Problem(slug) is { } badSlug)
            throw new CuelineException(badSlug);

        var numbered = steps.Count(s => s.Number is not null);

        if (skipUntilStep < 0)
            throw new ArgumentOutOfRangeException(
                nameof(skipUntilStep), skipUntilStep, "SkipUntilStep cannot be negative.");

        if (skipUntilStep > numbered)
            throw new ArgumentOutOfRangeException(
                nameof(skipUntilStep),
                skipUntilStep,
                $"Story '{slug}' asks to cut everything up to step {skipUntilStep}, but it only has " +
                $"{numbered}. Cutting the whole film is never what someone meant — this is what " +
                "a removed step looks like when the attribute was left behind.");

        SkipUntilStep = skipUntilStep;
        Since = since;

        CheckLanguages(slug, steps, DeclaredTitles, DeclaredDescriptions);
        CheckAgendas(slug, steps, Languages);
        CheckReleases(slug, steps);
        CheckAnchors(slug, steps);
    }

    /// <summary>
    /// The release this story is new in, or <c>null</c>. See <see cref="CuelineStoryAttribute.Since"/>.
    /// </summary>
    public string? Since { get; }

    /// <summary>Identifier the finished film is published under.</summary>
    public string Slug { get; }

    /// <summary>
    /// Title declared on the story itself for every language, if any — <see cref="CuelineStoryAttribute.Title"/>.
    /// Prefer <see cref="TitleFor"/>, which knows about the titles declared per language and about chapters.
    /// </summary>
    public string? Title { get; }

    /// <summary>
    /// Titles declared for single languages, by language — <see cref="CuelineTitleAttribute"/>. Prefer
    /// <see cref="TitleFor"/>.
    /// </summary>
    public IReadOnlyDictionary<string, string> DeclaredTitles { get; }

    /// <summary>
    /// What the film is about in every language, if the story declares it —
    /// <see cref="CuelineStoryAttribute.Description"/>. Prefer <see cref="DescriptionFor"/>.
    /// </summary>
    public string? Description { get; }

    /// <summary>
    /// Descriptions declared for single languages, by language — <see cref="CuelineDescriptionAttribute"/>.
    /// Prefer <see cref="DescriptionFor"/>.
    /// </summary>
    public IReadOnlyDictionary<string, string> DeclaredDescriptions { get; }

    /// <summary>Position among sibling stories in a catalog.</summary>
    public int Order { get; }

    /// <summary>The line of films the story is in, or <c>null</c> for the default line. See <see cref="CuelineStoryAttribute.Line"/>.</summary>
    public string? Line { get; }

    /// <summary>
    /// The settings of <c>cueline.json</c> this story changes for its own films, sorted by key. See
    /// <see cref="CuelineSettingAttribute"/>.
    /// </summary>
    public IReadOnlyDictionary<string, string?> Settings { get; }

    /// <summary>How much of the opening is cut from the finished film. See the attribute.</summary>
    public int SkipUntilStep { get; }

    /// <summary>Whether the picture differs between languages. See the attribute.</summary>
    public bool PerLanguage { get; }

    /// <summary>
    /// Whatever else the story says about itself, by name. Cueline reads none of it — see
    /// <see cref="CuelineMetaAttribute"/>.
    /// </summary>
    public IReadOnlyDictionary<string, string> Meta { get; private init; }

    /// <summary>Every position in the story, in order, including the off-camera ones.</summary>
    public IReadOnlyList<StoryStep> Steps { get; }

    /// <summary>
    /// Every language this story says anything in, in the order they first appear. Stable across
    /// runs on purpose: the generated artifacts are compared against each other and against
    /// recorded expectations, and a set that reorders itself would make every comparison noise.
    /// </summary>
    public IReadOnlyList<string> Languages { get; }

    /// <summary>
    /// The film's title in one language: the title declared for that language
    /// (<see cref="CuelineTitleAttribute"/>), else the one declared for every language
    /// (<see cref="Title"/>), else the first chapter opened in that language, else the slug.
    /// <para>
    /// A declared title always wins over a chapter, because declaring one says the film's name and
    /// its opening chapter differ. Without one, the opening chapter of a tutorial is its subject,
    /// which is why a well-written story needs no title of its own.
    /// </para>
    /// </summary>
    public string TitleFor(string language)
    {
        if (DeclaredTitles.TryGetValue(LanguageCode.NormalizeOrLower(language), out var declared))
            return declared;

        return Title
            ?? Steps.Select(s => s.Step.ChapterFor(language)).FirstOrDefault(chapter => chapter is not null)
            ?? Slug;
    }

    /// <summary>
    /// What the film is about in one language, as the story declares it: the description for that
    /// language (<see cref="CuelineDescriptionAttribute"/>), else the one for every language
    /// (<see cref="Description"/>), else <c>null</c>.
    /// <para>
    /// A story that declares none still gets a description beside its film: the cut takes the first
    /// paragraph of the narration in that language. That is left to the cut because the cut reads the
    /// narration as the viewer does, with the pronunciation tokens written out.
    /// </para>
    /// </summary>
    public string? DescriptionFor(string language)
        => DeclaredDescriptions.TryGetValue(LanguageCode.NormalizeOrLower(language), out var declared) ? declared : Description;

    /// <summary>The same story saying <paramref name="meta"/> about itself: its own meta with the declared defaults filled in.</summary>
    internal Story WithMeta(IReadOnlyDictionary<string, string> meta) => this with { Meta = meta };

    /// <summary>
    /// Every language a story names is a language code. Why here: Cue and Chapter keep a typo as written,
    /// lower-cased, so that the story stops when it is first read, with the step that wrote it — not
    /// later, as a film in a language the project does not ship.
    /// </summary>
    private static void CheckLanguages(
        string slug, IReadOnlyList<StoryStep> steps, IReadOnlyDictionary<string, string> titles,
        IReadOnlyDictionary<string, string> descriptions)
    {
        foreach (var step in steps)
        {
            if (step.Step.Languages.FirstOrDefault(l => !LanguageCode.IsValid(l)) is { } wrong)
                throw new CuelineException(
                    $"Step {step.Number?.ToString(CultureInfo.InvariantCulture) ?? "(off camera)"} of '{slug}' speaks in '{wrong}', " +
                    $"which is not a language code. Write {LanguageHint} in " +
                    $"{nameof(Step)}.{nameof(Step.Cue)}(...) and {nameof(Step)}.{nameof(Step.Chapter)}(...).");
        }

        CheckDeclared(titles.Keys, "[CuelineTitle]");
        CheckDeclared(descriptions.Keys, "[CuelineDescription]");

        void CheckDeclared(IEnumerable<string> languages, string attribute)
        {
            if (languages.FirstOrDefault(l => !LanguageCode.IsValid(l)) is { } wrong)
                throw new CuelineException(
                    $"'{slug}' has a {attribute} in '{wrong}', which is not a language code. Write {LanguageHint} as its first argument.");
        }
    }

    private const string LanguageHint = "a BCP 47 code such as \"en\", \"pl\" or \"en-GB\"";

    /// <summary>
    /// An agenda lists the chapters after it, so one with none after it in some language would be
    /// a slate with a heading and nothing under it. Said here, when the story is read without
    /// a browser, rather than after a recording has been paid for.
    /// </summary>
    private static void CheckAgendas(string slug, IReadOnlyList<StoryStep> steps, IReadOnlyList<string> languages)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            if (!steps[i].Step.IsAgenda)
                continue;

            foreach (var language in languages)
            {
                if (!steps.Skip(i + 1).Any(s => s.Step.ChapterFor(language) is not null))
                    throw new CuelineException(
                        $"Step {steps[i].Number} of '{slug}' is an agenda, but no chapter follows it in " +
                        $"'{language}'. An agenda lists the chapters after it; open them with " +
                        $"{nameof(Step)}.{nameof(Step.Chapter)}(\"{language}\", ...) on the steps that start them.");
            }
        }
    }

    /// <summary>
    /// A release is marked on a step that opens a chapter, because a chapter is what a "What's new"
    /// film can be cut at.
    /// </summary>
    private static void CheckReleases(string slug, IReadOnlyList<StoryStep> steps)
    {
        foreach (var step in steps.Where(s => s.Step.SinceVersion is not null))
        {
            if (step.Step.Languages.All(language => step.Step.ChapterFor(language) is null))
                throw new CuelineException(
                    $"Step {step.Number} of '{slug}' is marked as new in {step.Step.SinceVersion}, but it " +
                    "opens no chapter. Mark the step that opens the new chapter, or the whole story " +
                    $"with [CuelineStory(Since = \"{step.Step.SinceVersion}\")].");
        }
    }

    /// <summary>
    /// A link has to lead to one step. Two steps with one name, or a name that is some other step's
    /// number, would send a "?" button to the wrong place without anybody noticing.
    /// </summary>
    private static void CheckAnchors(string slug, IReadOnlyList<StoryStep> steps)
    {
        var seen = new Dictionary<string, int?>(StringComparer.Ordinal);

        foreach (var step in steps.Where(s => s.Step.AnchorId is not null))
        {
            var id = step.Step.AnchorId!;

            if (id.StartsWith("step-", StringComparison.Ordinal) && int.TryParse(id[5..], out _))
                throw new CuelineException(
                    $"Step {step.Number} of '{slug}' is anchored as \"{id}\", which is how an unnamed step's " +
                    "number is written. Name it after what it does, such as \"export-csv\".");

            if (!seen.TryAdd(id, step.Number))
                throw new CuelineException(
                    $"Steps {seen[id]} and {step.Number} of '{slug}' are both anchored as \"{id}\". A link leads " +
                    "to one step; give each its own name.");
        }
    }
}

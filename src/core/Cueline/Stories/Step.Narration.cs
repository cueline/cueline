using Cueline.Artifacts;

namespace Cueline;

public sealed partial class Step
{
    /// <summary>Paragraphs of narration, per language, in the order they were added.</summary>
    private readonly Dictionary<string, List<string>> _cues = new(StringComparer.Ordinal);

    /// <summary>Chapter opened by this step, per language. At most one per language.</summary>
    private readonly Dictionary<string, string> _chapters = new(StringComparer.Ordinal);

    /// <summary>Languages in first-seen order, so generated artifacts are byte-stable.</summary>
    private readonly List<string> _languages = [];

    /// <summary>Languages this step says anything in, in first-seen order.</summary>
    public IReadOnlyList<string> Languages => _languages;

    /// <summary>
    /// Adds narration in one language. Every call <b>appends</b>, so several calls in the same
    /// language build up paragraphs one after another; passing several arguments is shorthand for
    /// exactly that.
    /// <para>
    /// A paragraph boundary is a pause for the narrator and a separate subtitle line, which is why
    /// paragraphs are arguments rather than blank lines inside one string: the pause is a decision,
    /// and decisions should survive a reformat.
    /// </para>
    /// </summary>
    public Step Cue(string language, params string[] paragraphs)
    {
        var key = LanguageCode.NormalizeOrLower(language);

        RefuseOffCamera(
            "An off-camera step cannot be narrated: it has no step number and its time is cut " +
            "out of the film, so the line would be synthesised and then silently dropped. Use " +
            $"{nameof(Step)}.{nameof(Still)}() if the viewer is meant to hear something here.");

        ArgumentNullException.ThrowIfNull(paragraphs);

        if (paragraphs.Length == 0)
            throw new ArgumentException("Cue needs at least one paragraph to say.", nameof(paragraphs));

        // Checked before the language is added, so a refused call leaves the step as it was.
        if (paragraphs.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException(
                "A narration paragraph cannot be empty — it would become an empty audio clip, " +
                "and silence in the middle of a film is indistinguishable from a bug.",
                nameof(paragraphs));

        Lines(key).AddRange(paragraphs.Select(paragraph => paragraph.Trim()));

        return this;
    }

    /// <summary>
    /// Marks this step as the start of a chapter, in one language.
    /// <para>
    /// Chapters are deliberately sparse. A thirty-step film wants about six of them; a title on
    /// every step turns the chapter list into a wall nobody reads, and the written guide does not
    /// need one at all, because the narration already is the instruction.
    /// </para>
    /// <para>
    /// The first chapter of a story doubles as the film's title in that language, so a story
    /// usually needs no metadata of its own. A title the story declares —
    /// <see cref="CuelineStoryAttribute.Title"/> or <see cref="CuelineTitleAttribute"/> — wins over it.
    /// </para>
    /// </summary>
    public Step Chapter(string language, string title)
    {
        var key = LanguageCode.NormalizeOrLower(language);

        RefuseOffCamera(
            "An off-camera step cannot open a chapter: it has no place on the film's timeline, " +
            "so the chapter would have no start.");

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("A chapter title cannot be empty.", nameof(title));

        if (_chapters.ContainsKey(key))
            throw new InvalidOperationException(
                $"This step already opens a chapter in '{key}'. A step starts at most one chapter " +
                "per language; a second call is a mistake rather than more content — unlike " +
                $"{nameof(Cue)}, which appends.");

        Track(key);
        _chapters[key] = title.Trim();

        return this;
    }

    /// <summary>
    /// The release this step's chapter is new in, or <c>null</c>. See <see cref="Since"/>.
    /// </summary>
    public string? SinceVersion { get; private set; }

    /// <summary>
    /// Marks the chapter this step opens as new in a release, so that <c>cueline whats-new</c> puts it
    /// into that release's "What's new" film.
    /// <code>
    /// Step.Do(() => Editor.OpenMusicAsync())
    ///     .Chapter("en", "Music under the narration")
    ///     .Since("2.4"),
    /// </code>
    /// <para>
    /// For one new chapter in a story that is otherwise old. A story that is new as a whole says so
    /// once, with <c>[CuelineStory(Since = "2.4")]</c>. The step has to open a chapter: a chapter is
    /// what the film can be cut at, and what the release notes can name.
    /// </para>
    /// </summary>
    /// <param name="version">The release, as the release notes write it: <c>"2.4"</c>, <c>"2.4.1"</c>.</param>
    public Step Since(string version)
    {
        if (string.IsNullOrWhiteSpace(version))
            throw new ArgumentException("A release needs a name, such as \"2.4\".", nameof(version));

        RefuseOffCamera(
            "An off-camera step cannot be new in a release: it opens no chapter and is cut out of " +
            "the film, so there would be nothing to show.");

        SinceVersion = version.Trim();

        return this;
    }

    /// <summary>
    /// What happens on a word of the narration, by the name its cue gives it (<c>""</c> for the one
    /// unnamed word). See <see cref="At(string, Func{Task})"/>.
    /// </summary>
    public IReadOnlyDictionary<string, Func<Task>> WordActions => _wordActions;

    private readonly Dictionary<string, Func<Task>> _wordActions = new(StringComparer.Ordinal);

    /// <summary>
    /// Does something at the moment the narrator says a word — usually lights the element the word is
    /// about. The cue marks the word with <c>[[at:name|words]]</c>, and every language marks it in its
    /// own sentence:
    /// <code>
    /// Step.Still()
    ///     .Cue("en", "Your changes are kept when you press [[at:save|Save]], and lost with [[at:cancel|Cancel]].")
    ///     .Cue("pl", "Zmiany zostają po [[at:save|Zapisz]], a znikają po [[at:cancel|Anuluj]].")
    ///     .At("save", () => Camera.LightAsync(Editor.SaveButton))
    ///     .At("cancel", () => Camera.LightAsync(Editor.CancelButton)),
    /// </code>
    /// <para>
    /// On screen and to the narrator the bracket is the words it wraps — "Save" — so subtitles, the
    /// guide and the spoken clip are exactly what they would be without it, and no clip is said again
    /// for it. The moment is the start of the first word inside the bracket, as the speech service
    /// timed it (<c>"wordTimings": true</c>) or, for an engine that cannot tell, estimated from the
    /// length of the words before it.
    /// </para>
    /// <para>
    /// Runs beside the step's own action, while the step plays: keep it to lighting or pointing
    /// (<see cref="ICamera.LightAsync"/>), not to clicking. In a film recorded once for several
    /// languages the moment is the first language's; a story filmed per language follows each
    /// language's own. On a run without narration — a plain test, the measuring run, the guide's
    /// pictures — every word's action runs once, in order, before the step's own.
    /// </para>
    /// </summary>
    /// <param name="name">The name in the cue's <c>[[at:name|words]]</c>.</param>
    /// <param name="action">What to do when the word is said.</param>
    public Step At(string name, Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(action);

        if (Kind is StepKind.OffCamera or StepKind.Clip)
            throw new InvalidOperationException(
                "Only a step that is filmed can do something on a word: an off-camera step is cut out of the " +
                "film, and a clip or an agenda plays a file of its own while nothing happens on screen.");

        var key = name.Trim();

        if (key.Length > 0 && !WordMarks.IsName(key))
            throw new ArgumentException(
                $"\"{name}\" cannot name a word. Use letters, digits, hyphens and underscores, such as \"save\".", nameof(name));

        if (!_wordActions.TryAdd(key, action))
            throw new InvalidOperationException(
                key.Length == 0
                    ? "This step already does something on its [[at:...]] word. Name them to have more than one: [[at:save|Save]] and .At(\"save\", ...)."
                    : $"This step already does something on the word named '{key}'.");

        return this;
    }

    /// <summary>
    /// Does something at the moment the narrator says the one word a cue marks with <c>[[at:words]]</c>
    /// — <see cref="At(string, Func{Task})"/> for a step with a single marked word, which needs no name.
    /// </summary>
    /// <param name="action">What to do when the word is said.</param>
    public Step At(Func<Task> action) => At(string.Empty, action);

    /// <summary>Narration paragraphs in one language, or empty when the step is silent in it.</summary>
    public IReadOnlyList<string> CuesFor(string language)
        => _cues.TryGetValue(LanguageCode.NormalizeOrLower(language), out var lines) ? lines : [];

    /// <summary>The chapter this step opens in one language, or <c>null</c> when it opens none.</summary>
    public string? ChapterFor(string language)
        => _chapters.TryGetValue(LanguageCode.NormalizeOrLower(language), out var title) ? title : null;

    private List<string> Lines(string language)
    {
        if (_cues.TryGetValue(language, out var existing))
            return existing;

        Track(language);

        return _cues[language] = [];
    }

    private void Track(string language)
    {
        if (!_cues.ContainsKey(language) && !_chapters.ContainsKey(language))
            _languages.Add(language);
    }
}

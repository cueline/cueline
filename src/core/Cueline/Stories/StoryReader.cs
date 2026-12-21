using System.Reflection;

using Cueline.Artifacts;

namespace Cueline;

/// <summary>
/// Reads a story <b>without opening a browser and without performing a single action</b>.
/// <para>
/// This is the first thing that runs, and everything downstream depends on it: the narrator is
/// synthesised before a frame is recorded, so that the picture can wait for the sentence instead of
/// the sentence being stretched over whatever the picture happened to do. That ordering is the
/// difference between an instructional film and a sped-up test.
/// </para>
/// <para>
/// To make it possible, reading creates the story class and calls its <c>Story</c> method. Both are
/// safe as long as the class obeys one rule: <b>everything that touches the page lives inside an
/// action lambda.</b> Lambdas are collected, never invoked, so a page object mentioned inside one
/// costs nothing here. A page touched in a constructor, a field initialiser or the body of
/// <c>Story</c> itself will fail this read — loudly, and long before anyone has paid for speech.
/// </para>
/// </summary>
internal static class StoryReader
{
    /// <summary>
    /// The method that returns the steps. A convention rather than an attribute: one name to know,
    /// nothing to remember to put above it.
    /// </summary>
    public const string MethodName = "Story";

    private const BindingFlags Lookup =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>Whether this type tells a story at all.</summary>
    public static bool Describes(Type type) => FindMethod(type) is not null;

    /// <summary>Reads the story told by a type.</summary>
    public static Story Read(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        var method = FindMethod(type)
            ?? throw new CuelineException(
                $"'{type.FullName}' has no {MethodName}() method returning {nameof(IEnumerable<Step>)}<{nameof(Step)}>.");

        var steps = Number(Invoke(type, method));
        var declared = type.GetCustomAttribute<CuelineStoryAttribute>();

        return new Story(
            slug: declared?.Slug ?? Slug.From(type),
            title: Trimmed(declared?.Title),
            order: declared?.Order ?? 0,
            skipUntilStep: declared?.SkipUntilStep ?? 0,
            perLanguage: declared?.PerLanguage ?? false,
            steps: steps,
            meta: Meta(type),
            since: Trimmed(declared?.Since),
            line: LineOf(declared),
            settings: Settings(type),
            titles: PerLanguage<CuelineTitleAttribute>(type, title => (title.Language, title.Title), "title"),
            description: Trimmed(declared?.Description),
            descriptions: PerLanguage<CuelineDescriptionAttribute>(type, description => (description.Language, description.Description), "description"));
    }

    /// <summary>
    /// What the story lays over <c>cueline.json</c> for its own films — its line and its
    /// <c>[CuelineSetting]</c>s — read from its attributes alone, without calling <c>Story</c>.
    /// <para>
    /// What a run opens its browser with and what the command line cuts with are the same settings
    /// because both lay this scope over the file (see <see cref="ProjectRoot.ConfigFor"/>). Never a
    /// variant: a variant is cut from the recording, and is not something a recording can see.
    /// </para>
    /// </summary>
    /// <exception cref="CuelineException">A setting is unknown, may not differ per story, or is set twice.</exception>
    public static ConfigScope ScopeOf(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        var settings = Settings(type);

        return new ConfigScope(
            LineOf(type.GetCustomAttribute<CuelineStoryAttribute>()),
            settings.Count > 0 ? settings : null);
    }

    private static string? LineOf(CuelineStoryAttribute? declared) => Trimmed(declared?.Line);

    /// <summary>What the story wrote, trimmed, or <c>null</c> for nothing but white space.</summary>
    private static string? Trimmed(string? written) => string.IsNullOrWhiteSpace(written) ? null : written.Trim();

    /// <summary>
    /// Reads the story told by a type as the project sees it: with the defaults <c>"meta"</c> in
    /// <c>cueline.json</c> declares — for the story's line — filled in for every name the story does
    /// not say. Nothing is checked here: the build checks it (the analyzer), and so does
    /// <c>cueline stories</c>; see <see cref="StoryChecks"/>.
    /// </summary>
    /// <param name="type">The story class.</param>
    /// <param name="config">The project's settings, as <see cref="ProjectConfig.Load"/> reads them.</param>
    public static Story Read(Type type, ProjectConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var story = Read(type);

        if (config.Meta.Count == 0 && config.Lines.Count == 0)
            return story;

        string? line;

        try
        {
            line = FilmLines.Resolve(config, story.Line);
        }
        catch (ProjectConfigException)
        {
            // A line that does not exist is said where the story's settings are laid — and by the
            // build — with the lines it could have meant. Defaults are not guessed for it.
            return story;
        }

        var declared = MetaDeclarations.For(config, line);

        if (declared.Count == 0)
            return story;

        var meta = StoryChecks.WithDefaults(story.Meta, declared);

        return meta.Count == story.Meta.Count ? story : story.WithMeta(meta);
    }

    /// <summary>
    /// The settings the story changes for its own films — see <see cref="CuelineSettingAttribute"/> —
    /// each checked against <c>cueline.json</c>'s keys now, when the story is read, rather than when a
    /// film that has already been recorded is cut. Sorted by key, for the same reason as <see cref="Meta"/>.
    /// </summary>
    private static SortedDictionary<string, string?> Settings(Type type)
    {
        var settings = new SortedDictionary<string, string?>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var declared in type.GetCustomAttributes<CuelineSettingAttribute>())
        {
            if (!seen.Add(declared.Key))
                throw new CuelineException(
                    $"'{type.Name}' sets '{declared.Key}' twice with [CuelineSetting]. A setting has one value for a film; keep one.");

            try
            {
                ConfigLayers.ParseSetting(declared.Key, declared.Value);
            }
            catch (ProjectConfigException ex)
            {
                throw new CuelineException($"'{type.Name}': {ex.Message}", ex);
            }

            settings[declared.Key] = declared.Value;
        }

        return settings;
    }

    /// <summary>
    /// Whatever else the story says about itself. Cueline reads none of it — see
    /// <see cref="CuelineMetaAttribute"/>.
    /// <para>
    /// Sorted by name, because these end up in a generated file and that file is compared byte for
    /// byte across three operating systems. Reflection does not promise an order.
    /// </para>
    /// </summary>
    private static Dictionary<string, string> Meta(Type type)
    {
        var meta = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var declared in type.GetCustomAttributes<CuelineMetaAttribute>().OrderBy(a => a.Name, StringComparer.Ordinal))
        {
            if (!meta.TryAdd(declared.Name, declared.Value))
                throw new CuelineException(
                    $"'{type.Name}' says '{declared.Name}' twice. A name means one thing about "
                    + "a story, and two answers to it is a mistake rather than a list.");
        }

        return meta;
    }

    /// <summary>
    /// What the story declares for single languages — <see cref="CuelineTitleAttribute"/>,
    /// <see cref="CuelineDescriptionAttribute"/> — by language. Two for one language is said here, when
    /// the story is read, rather than one of them quietly winning on the card.
    /// </summary>
    /// <param name="type">The story class.</param>
    /// <param name="read">The language and the text of one attribute.</param>
    /// <param name="what">"title" or "description", for the message.</param>
    private static SortedDictionary<string, string> PerLanguage<TAttribute>(
        Type type, Func<TAttribute, (string Language, string Text)> read, string what)
        where TAttribute : Attribute
    {
        var declared = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var attribute = typeof(TAttribute).Name[..^nameof(Attribute).Length];

        foreach (var (language, text) in type.GetCustomAttributes<TAttribute>().Select(read))
        {
            if (!declared.TryAdd(language, text))
                throw new CuelineException(
                    $"'{type.Name}' declares its {what} in '{language}' twice with [{attribute}]: " +
                    $"\"{declared[language]}\" and \"{text}\". A film has one {what} in a language; keep one.");
        }

        return declared;
    }

    /// <summary>
    /// Walks the inheritance chain by hand. Reflection hands back a type's own private methods and
    /// its inherited public and protected ones, but not a base class's private ones — and a story
    /// written on someone's own base class is a case we promised to support.
    /// </summary>
    private static MethodInfo? FindMethod(Type? type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var method = current
                .GetMethods(Lookup | BindingFlags.DeclaredOnly)
                .FirstOrDefault(m => m.Name == MethodName
                    && m.GetParameters().Length == 0
                    && typeof(IEnumerable<Step>).IsAssignableFrom(m.ReturnType));

            if (method is not null)
                return method;
        }

        return null;
    }

    private static IReadOnlyList<Step> Invoke(Type type, MethodInfo method)
    {
        var instance = Create(type);

        try
        {
            var result = method.Invoke(instance, null)
                ?? throw new CuelineException(
                    $"'{type.FullName}.{MethodName}()' returned null instead of a list of steps.");

            return [.. (IEnumerable<Step>)result];
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw new CuelineException(
                $"'{type.FullName}.{MethodName}()' failed while the story was being read, before any " +
                "browser was opened. Everything that touches the page belongs inside an action " +
                $"lambda — see {nameof(StoryReader)} — because the narration has to be readable " +
                "without one.",
                ex.InnerException);
        }
    }

    private static object Create(Type type)
    {
        try
        {
            return Activator.CreateInstance(type, nonPublic: true)
                ?? throw new CuelineException($"Could not create '{type.FullName}'.");
        }
        catch (Exception ex) when (ex is not CuelineException)
        {
            throw new CuelineException(
                $"Could not create '{type.FullName}' to read its story. A story class needs " +
                "a parameterless constructor that does nothing but assign fields: reading happens " +
                "with no browser, no configuration and no network.",
                ex);
        }
    }

    /// <summary>
    /// Numbers the steps by position. Off-camera work is skipped, so it neither takes a number nor
    /// shifts the ones after it — every sentence and every measured time stays keyed to the action
    /// it belongs to, no matter how much cleanup grows between them.
    /// </summary>
    private static List<StoryStep> Number(IReadOnlyList<Step> steps)
    {
        var numbered = new List<StoryStep>(steps.Count);
        var next = 1;

        foreach (var step in steps)
        {
            if (step.Kind == StepKind.OffCamera)
            {
                numbered.Add(new StoryStep(null, step));
                continue;
            }

            CheckWords(step, next);
            numbered.Add(new StoryStep(next++, step));
        }

        return numbered;
    }

    /// <summary>
    /// Holds a step's marked words (<c>[[at:save|Save]]</c>) and its <see cref="Step.At(string, Func{Task})"/>
    /// to each other, in every language it says something in. A word marked with nothing to do on it,
    /// or something to do on a word no language marks, is found here — before anything is said or
    /// recorded — and not by watching a film in which nothing lit up.
    /// </summary>
    private static void CheckWords(Step step, int number)
    {
        var registered = step.WordActions.Keys.ToHashSet(StringComparer.Ordinal);

        if (step.Kind == StepKind.Clip && step.Languages.Any(l => step.CuesFor(l).Any(WordMarks.Any)))
            throw new CuelineException(
                $"Step {number} is a clip or an agenda and marks a word with [[at:...]]. Nothing is on screen to light " +
                "while a clip plays; take the mark out, or put it on a step that is filmed.");

        foreach (var language in step.Languages)
        {
            var cues = step.CuesFor(language);

            if (cues.Count == 0)
                continue;

            var marked = Marked(cues, registered, number, language);

            foreach (var name in registered.Where(n => !marked.Contains(n)))
                throw new CuelineException(
                    $"Step {number} does something on " + (name.Length == 0 ? "its [[at:...]] word" : $"the word '{name}'") +
                    $", and its '{language}' narration marks no such word. Mark it in every language: " +
                    (name.Length == 0 ? "[[at:Save]]." : $"[[at:{name}|...]]."));
        }

        if (registered.Count > 0 && step.Languages.All(l => step.CuesFor(l).Count == 0))
            throw new CuelineException(
                $"Step {number} does something on a word, and says nothing. Add the cue that says the word, marked with [[at:...]].");
    }

    /// <summary>The names of the words a language's cues mark, each checked against what the step does on its words.</summary>
    private static HashSet<string> Marked(IReadOnlyList<string> cues, HashSet<string> registered, int number, string language)
    {
        var marked = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (name, words) in cues.SelectMany(WordMarks.Read))
        {
            var shown = name.Length == 0 ? "[[at:...]]" : $"[[at:{name}|...]]";

            if (string.IsNullOrWhiteSpace(words))
                throw new CuelineException($"Step {number} marks {shown} in '{language}' around no words. Write the word after the bar: [[at:save|Save]].");

            if (name.Length > 0 && !WordMarks.IsName(name))
                throw new CuelineException(
                    $"Step {number} marks a word named '{name}' in '{language}'. A name is letters, digits, hyphens and underscores.");

            if (!marked.Add(name))
                throw new CuelineException(
                    $"Step {number} marks {shown} twice in '{language}'. A word happens once; name the other one differently.");

            if (!registered.Contains(name))
                throw new CuelineException(
                    $"Step {number} marks {shown} in '{language}', and nothing happens on it. Add " +
                    (name.Length == 0 ? ".At(() => ...)" : $".At(\"{name}\", () => ...)") + " to the step, or take the mark out.");
        }

        return marked;
    }
}

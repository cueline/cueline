// Compiled into Cueline and, linked, into Cueline.Analyzers (netstandard2.0). See SettingKey.cs.
using System.Globalization;

namespace Cueline.Artifacts;

/// <summary>
/// What is checked about a story against <c>cueline.json</c>: its <c>[CuelineMeta]</c> against
/// <c>"meta"</c>, its <c>[CuelineSetting]</c>s against the keys, its line against <c>"lines"</c>, and
/// its <c>Order</c> against its line's other stories.
/// <para>
/// One checker for every way a project is built: the Roslyn analyzer runs it while the project
/// compiles, and <c>cueline stories</c> and <c>cueline doctor</c> run it for a project the analyzer
/// does not see — stories in another language, or a build with the analyzer off. Same code, same
/// codes, same words.
/// </para>
/// </summary>
internal static class StoryChecks
{
    /// <summary>
    /// The story's meta with the defaults of every name it does not say filled in. A name without a
    /// default stays unsaid.
    /// </summary>
    /// <param name="said">What the story says with <c>[CuelineMeta]</c>.</param>
    /// <param name="declared">The declarations for the story's line, by name.</param>
    public static IReadOnlyDictionary<string, string> WithDefaults(
        IReadOnlyDictionary<string, string> said, IReadOnlyDictionary<string, MetaDeclaration> declared)
    {
        var meta = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var pair in said)
            meta[pair.Key] = pair.Value;

        foreach (var declaration in declared.Values)
        {
            if (declaration.Default is { } value && !meta.ContainsKey(declaration.Name))
                meta[declaration.Name] = value;
        }

        return meta;
    }

    /// <summary>
    /// What is wrong with a story's meta: a required name it does not say (a default says it for the
    /// story), a name nothing declares, a value not of the name's type or not among its values. Nothing
    /// when <c>"meta"</c> declares nothing — then anything goes, as it always has.
    /// </summary>
    /// <param name="slug">What the story publishes as, for the message.</param>
    /// <param name="said">What the story says with <c>[CuelineMeta]</c>.</param>
    /// <param name="declared">The declarations for the story's line, by name.</param>
    /// <param name="line">The story's line, for the message, or <c>null</c>.</param>
    public static IReadOnlyList<StoryProblem> Meta(
        string slug, IReadOnlyDictionary<string, string> said, IReadOnlyDictionary<string, MetaDeclaration> declared, string? line = null)
    {
        var problems = new List<StoryProblem>();

        foreach (var name in said.Keys.OrderBy(n => n, StringComparer.Ordinal))
        {
            if (MetaValue(slug, name, said[name], declared, line) is { } wrong)
                problems.Add(wrong);
        }

        problems.AddRange(MissingMeta(slug, said, declared, line));

        return problems;
    }

    /// <summary>
    /// What is wrong with one name a story says: one nothing declares, or a value not of its type or
    /// not among its values. <c>null</c> when nothing is — and when <c>"meta"</c> declares nothing.
    /// </summary>
    /// <param name="slug">What the story publishes as, for the message.</param>
    /// <param name="name">The name, as <c>[CuelineMeta]</c> says it.</param>
    /// <param name="value">The value, as <c>[CuelineMeta]</c> says it.</param>
    /// <param name="declared">The declarations for the story's line, by name.</param>
    /// <param name="line">The story's line, for the message, or <c>null</c>.</param>
    public static StoryProblem? MetaValue(
        string slug, string name, string value, IReadOnlyDictionary<string, MetaDeclaration> declared, string? line = null)
    {
        if (declared.Count == 0)
            return null;

        var where = Where(line);

        if (!declared.TryGetValue(name, out var declaration))
        {
            return new StoryProblem(
                StoryCodes.UnknownMeta,
                $"Meta \"{name}\" of story \"{slug}\" is not declared {where}." +
                SettingPaths.DidYouMean(SettingPaths.Closest(name, declared.Keys)) +
                $" Declared: {List(declared.Keys.OrderBy(n => n, StringComparer.Ordinal))}.",
                slug);
        }

        return Value(declaration, value, $"Meta \"{name}\" of story \"{slug}\"", where, slug);
    }

    /// <summary>The required names a story does not say, and no default says for it.</summary>
    /// <param name="slug">What the story publishes as, for the message.</param>
    /// <param name="said">What the story says with <c>[CuelineMeta]</c>.</param>
    /// <param name="declared">The declarations for the story's line, by name.</param>
    /// <param name="line">The story's line, for the message, or <c>null</c>.</param>
    public static IReadOnlyList<StoryProblem> MissingMeta(
        string slug, IReadOnlyDictionary<string, string> said, IReadOnlyDictionary<string, MetaDeclaration> declared, string? line = null)
    {
        var problems = new List<StoryProblem>();
        var where = Where(line);

        foreach (var declaration in declared.Values.OrderBy(d => d.Name, StringComparer.Ordinal))
        {
            if (!declaration.Required || said.ContainsKey(declaration.Name) || declaration.Default is not null)
                continue;

            var takes = declaration.Values.Count > 0 ? $" It takes: {List(declaration.Values)}." : string.Empty;

            problems.Add(new StoryProblem(
                StoryCodes.MissingMeta,
                $"Story \"{slug}\" has no meta \"{declaration.Name}\" (required {where}). " +
                $"Add [CuelineMeta(\"{declaration.Name}\", \"...\")].{takes}",
                slug));
        }

        return problems;
    }

    /// <summary>
    /// What is wrong with the declarations themselves: a type that is not <c>string</c>, <c>int</c> or
    /// <c>bool</c>, a default or a value not of the type, a default not among the values.
    /// </summary>
    /// <param name="declared">The declarations, by name.</param>
    /// <param name="line">The line they are for, for the message, or <c>null</c> for the file as it stands.</param>
    public static IReadOnlyList<StoryProblem> Declarations(IReadOnlyDictionary<string, MetaDeclaration> declared, string? line = null)
    {
        var problems = new List<StoryProblem>();
        var where = Where(line);

        foreach (var declaration in declared.Values.OrderBy(d => d.Name, StringComparer.Ordinal))
        {
            var what = $"Meta \"{declaration.Name}\" {where}";

            if (!MetaDeclaration.Types.Contains(declaration.Type))
            {
                problems.Add(new StoryProblem(
                    StoryCodes.MetaDeclaration,
                    $"{what} has \"type\": \"{declaration.Type}\"; a type is one of {List(MetaDeclaration.Types)}."));
                continue;
            }

            foreach (var value in declaration.Values)
            {
                if (Normalize(declaration.Type, value) is null)
                    problems.Add(new StoryProblem(StoryCodes.MetaDeclaration, $"{what} lists \"{value}\" in \"values\", which is not {TypeWords(declaration.Type)}."));
            }

            if (declaration.Default is not { } @default)
                continue;

            if (Normalize(declaration.Type, @default) is not { } normal)
                problems.Add(new StoryProblem(StoryCodes.MetaDeclaration, $"{what} has \"default\": \"{@default}\", which is not {TypeWords(declaration.Type)}."));
            else if (declaration.Values.Count > 0 && !declaration.Values.Any(v => Normalize(declaration.Type, v) == normal))
                problems.Add(new StoryProblem(StoryCodes.MetaDeclaration, $"{what} has \"default\": \"{@default}\", which is not among its values: {List(declaration.Values)}."));
        }

        return problems;
    }

    /// <summary>
    /// What is wrong with the line a story names: one <c>"lines"</c> does not have. <c>null</c> when
    /// it names none, or one there is.
    /// </summary>
    /// <param name="slug">What the story publishes as, for the message.</param>
    /// <param name="line">The line the story names, or <c>null</c>.</param>
    /// <param name="lines">The names of the project's lines.</param>
    public static StoryProblem? Line(string slug, string? line, IReadOnlyCollection<string> lines)
    {
        if (line is null || string.IsNullOrWhiteSpace(line) || lines.Contains(line))
            return null;

        return new StoryProblem(StoryCodes.UnknownLine, $"Story \"{slug}\": " + UnknownName("line", line, lines, "lines"), slug);
    }

    /// <summary>
    /// Stories of one line with the same <c>Order</c>: one problem for every story after the first (by
    /// slug) that shares its number. An <c>Order</c> of 0 or below is no place at all, and may repeat.
    /// </summary>
    public static IReadOnlyList<StoryProblem> Orders(IEnumerable<OrderedStory> stories)
    {
        var problems = new List<StoryProblem>();

        // Only a story with a place in its line has a number to share (see StoryNumbering).
        var clashes = stories
            .Where(s => s.Order > 0)
            .GroupBy(s => (Line: s.Line ?? string.Empty, s.Order))
            .Where(g => g.Count() > 1)
            .OrderBy(g => g.Key.Line, StringComparer.Ordinal)
            .ThenBy(g => g.Key.Order);

        foreach (var clash in clashes)
        {
            var ordered = clash.OrderBy(s => s.Slug, StringComparer.Ordinal).ToList();
            var first = ordered[0];
            var inLine = first.Line is null ? string.Empty : $" in line \"{first.Line}\"";

            foreach (var story in ordered.Skip(1))
            {
                problems.Add(new StoryProblem(
                    StoryCodes.SameOrder,
                    $"Stories \"{first.Slug}\" and \"{story.Slug}\"{inLine} have the same Order {story.Order}: " +
                    "{number} would give both films one number, and nothing says which comes first. Give one of them another Order.",
                    story.Slug));
            }
        }

        return problems;
    }

    /// <summary>
    /// What is wrong with one <c>[CuelineSetting(key, value)]</c>: a key that is not a setting (with
    /// the one it most likely meant), one a story may not set, or a value a switch or a number cannot
    /// take. A value for a key read as JSON is left to the caller, which has a parser; see
    /// <see cref="NotJson"/>. <c>null</c> when nothing is wrong.
    /// </summary>
    /// <param name="keys">Every key of <c>cueline.json</c>.</param>
    /// <param name="key">The dotted key, as the attribute wrote it.</param>
    /// <param name="value">The value, as the attribute wrote it; <c>null</c> switches the setting off.</param>
    /// <param name="found">The key it names, when it names one.</param>
    public static StoryProblem? Setting(IReadOnlyList<SettingKey> keys, string key, string? value, out SettingKey? found)
    {
        found = Find(keys, key);

        if (found is null)
        {
            return new StoryProblem(
                StoryCodes.UnknownSetting,
                $"\"{key}\" is not a setting of cueline.json.{SettingPaths.DidYouMean(SettingPaths.Suggest(keys.Select(k => k.Path), key))}");
        }

        var named = found;

        if (!named.PerStory || keys.Any(k => !k.PerStory && k.Path.StartsWith(named.Path + ".", StringComparison.Ordinal)))
        {
            return new StoryProblem(
                StoryCodes.UnknownSetting,
                $"\"{key}\" is {ReachWords(named.Reach)}, so one story cannot set it. " +
                "Set it in cueline.json" + (named.PerLine ? ", or in the story's line." : "."));
        }

        if (value is null)
            return null;

        return named.Kind switch
        {
            SettingKind.Switch when !bool.TryParse(value.Trim(), out _) => new StoryProblem(
                StoryCodes.SettingValue, $"\"{key}\" is true or false, and \"{value}\" is not."),
            SettingKind.Number when !decimal.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out _) => new StoryProblem(
                StoryCodes.SettingValue, $"\"{key}\" is a number, written with a dot: \"0.5\" — and \"{value}\" is not."),
            _ => null,
        };
    }

    /// <summary>The problem with a value for a key read as JSON that does not parse.</summary>
    /// <param name="key">The dotted key.</param>
    /// <param name="value">The value as written.</param>
    /// <param name="why">What the parser said.</param>
    public static StoryProblem NotJson(string key, string value, string why)
        => new(
            StoryCodes.SettingValue,
            $"\"{key}\" takes JSON — an object or a list, as cueline.json would write it — and \"{value}\" is not: {why}");

    /// <summary>The key a dotted path names — <c>voices.pl.voice</c> is <c>voices.*.voice</c> — or <c>null</c>.</summary>
    public static SettingKey? Find(IReadOnlyList<SettingKey> keys, string dotted)
    {
        SettingKey? best = null;
        var bestLiteral = -1;

        foreach (var key in keys)
        {
            var literal = SettingPaths.Match(key.Path, dotted);

            if (literal > bestLiteral)
            {
                best = key;
                bestLiteral = literal;
            }
        }

        return best;
    }

    /// <summary>How far a key reaches, in words: <c>one setting for the whole project</c>.</summary>
    public static string ReachWords(SettingReach reach) => reach switch
    {
        SettingReach.Project => "one setting for the whole project",
        SettingReach.Line => "the same for every story of a line",
        _ => "a setting of one film",
    };

    /// <summary>"No line is called "x" in "lines" of cueline.json. Did you mean "y"? It has: a, b." — or that there are none.</summary>
    public static string UnknownName(string what, string name, IEnumerable<string> known, string section)
    {
        var names = known.OrderBy(n => n, StringComparer.Ordinal).ToList();

        return names.Count == 0
            ? $"No {what} is called \"{name}\": cueline.json has no \"{section}\"."
            : $"No {what} is called \"{name}\" in \"{section}\" of cueline.json.{SettingPaths.DidYouMean(SettingPaths.Closest(name, names))} " +
                $"It has: {string.Join(", ", names)}.";
    }

    /// <summary>
    /// A value as its type compares it — an int without leading zeros, a switch in lower case, text as
    /// written — or <c>null</c> when it is not of the type.
    /// </summary>
    public static string? Normalize(string type, string value)
    {
        switch (type)
        {
            case "int":
                return int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
                    ? number.ToString(CultureInfo.InvariantCulture)
                    : null;

            case "bool":
                return bool.TryParse(value.Trim(), out var flag) ? (flag ? "true" : "false") : null;

            default:
                return value;
        }
    }

    private static StoryProblem? Value(MetaDeclaration declaration, string value, string what, string where, string slug)
    {
        if (!MetaDeclaration.Types.Contains(declaration.Type))
            return null;

        if (Normalize(declaration.Type, value) is not { } normal)
        {
            return new StoryProblem(
                StoryCodes.MetaType,
                $"{what} is \"{value}\", and it is {TypeWords(declaration.Type)} {where}" +
                (declaration.Type == "int" ? ": a whole number, \"10\"." : ": \"true\" or \"false\"."),
                slug);
        }

        if (declaration.Values.Count == 0 || declaration.Values.Any(v => Normalize(declaration.Type, v) == normal))
            return null;

        return new StoryProblem(
            StoryCodes.MetaValue,
            $"{what} is \"{value}\", which is not allowed {where}." +
            SettingPaths.DidYouMean(SettingPaths.Closest(value, declaration.Values)) +
            $" Allowed: {List(declaration.Values)}.",
            slug);
    }

    private static string Where(string? line)
        => line is null ? "in cueline.json" : $"in cueline.json for line \"{line}\"";

    private static string TypeWords(string type) => type switch
    {
        "int" => "an int",
        "bool" => "a bool",
        _ => "a string",
    };

    private static string List(IEnumerable<string> names) => string.Join(", ", names);
}

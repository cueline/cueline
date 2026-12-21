using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cueline.Artifacts;

internal static partial class ConfigLayers
{
    /// <summary>
    /// What is wrong with one line: a key that is not a setting, or one that is the same for the whole
    /// project. Empty when nothing is.
    /// </summary>
    public static IReadOnlyList<string> CheckLine(string name, JsonObject line)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(line);

        var problems = new List<string>();

        if (Property(line, DefaultKey) is { } marker && marker.Value?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
            problems.Add($"\"lines.{name}.{marker.Key}\" in cueline.json is true or false: whether a story that names no line is in this one.");

        Check(
            line, prefix: null, k => k.PerLine, problems,
            (path, key) => RefusedInLine(name, path, key),
            path => $"\"{path}\" in line \"{name}\" of cueline.json is not a setting.",
            skip: DefaultKey);

        return problems;
    }

    /// <summary>
    /// Why a key cannot be in a line. A key of a section that is one for the whole project but for a
    /// few of its keys — <c>"index"</c>, whose <c>"show"</c> may differ per line — is said as the
    /// section, with the keys a line may change in it.
    /// </summary>
    private static string RefusedInLine(string name, string path, ConfigKey key)
    {
        var rule = ConfigKeys.RuleFor(key.Path);

        if (rule.Prefix == key.Path)
            return $"\"{path}\" in line \"{name}\" of cueline.json is {ReachWords(key)}, so it cannot differ between lines. " +
                "Set it once, outside \"lines\".";

        var section = string.Join('.', path.Split('.').Take(rule.Prefix.Split('.').Length));
        var allowed = ConfigKeys.Rules
            .Where(r => r.Prefix.StartsWith(rule.Prefix + ".", StringComparison.Ordinal) && r.Reach != SettingReach.Project)
            .Select(r => $"\"{r.Prefix[(rule.Prefix.Length + 1)..]}\"");

        return $"\"{section}\" in line \"{name}\" of cueline.json is {ReachWords(key)} but for {string.Join(", ", allowed)}, " +
            $"so \"{path}\" cannot differ between lines. Set it once, outside \"lines\".";
    }

    /// <summary>
    /// What is wrong with one variant: a key that is not a setting, or one the cut does not read alone —
    /// a variant is cut from the same recording, so it may change only what the cut lays on it.
    /// Empty when nothing is.
    /// </summary>
    public static IReadOnlyList<string> CheckVariant(string name, JsonObject variant)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(variant);

        var problems = new List<string>();

        Check(
            variant, prefix: null, k => k.PerVariant, problems,
            (path, key) => key.Reach != SettingReach.Film
                ? $"\"{path}\" in variant \"{name}\" of cueline.json is {ReachWords(key)}, so a variant cannot change it."
                : $"\"{path}\" in variant \"{name}\" of cueline.json is read while the story is recorded, and a variant " +
                    "is cut from the same recording — it may change only what the cut reads: the cards, the watermark, " +
                    "the agenda, the poster, the music, the encoding and where the film goes. Put it in a line, or in " +
                    "the story's [CuelineSetting], instead.",
            path => $"\"{path}\" in variant \"{name}\" of cueline.json is not a setting.",
            skip: null);

        return problems;
    }

    /// <summary>
    /// Everything wrong with the lines and variants of a file: for <c>cueline doctor</c>, which says it
    /// all at once rather than at the first film that trips on it. Empty when nothing is.
    /// </summary>
    public static IReadOnlyList<string> Problems(JsonObject file)
    {
        ArgumentNullException.ThrowIfNull(file);

        var problems = new List<string>();

        try
        {
            var lines = Section(file, "lines");

            FilmLines.Default(lines);

            foreach (var (name, line) in lines)
                problems.AddRange(CheckLine(name, line));

            // A pattern the index cannot search with is said now, not after a film is made.
            problems.AddRange(ExtraFiles(file, "index.extra"));

            foreach (var (name, line) in lines)
                problems.AddRange(ExtraFiles(line, $"lines.{name}.index.extra"));

            foreach (var (name, variant) in Section(file, "variants"))
                problems.AddRange(CheckVariant(name, variant));
        }
        catch (ProjectConfigException ex)
        {
            problems.Add(ex.Message);
        }

        return problems;
    }

    /// <summary>What is wrong with the <c>"files"</c> of each entry of <c>"index.extra"</c> in <paramref name="settings"/>.</summary>
    private static IEnumerable<string> ExtraFiles(JsonObject settings, string key)
    {
        if (Property(settings, "index")?.Value is not JsonObject index || Property(index, "extra")?.Value is not JsonArray extra)
            yield break;

        foreach (var entry in extra.OfType<JsonObject>())
        {
            // JSON's null reaches the entry as no list at all, which the index cannot walk; left out,
            // "files" means every file, so say that rather than fail later in cueline index.
            if (Property(entry, "files") is { Value: null })
            {
                yield return $"cueline.json: \"{key}\" has \"files\": null. Leave \"files\" out for every file in the folder, " +
                             "or list them, such as [\"*.pdf\"].";
                continue;
            }

            IEnumerable<JsonNode?> files = Property(entry, "files")?.Value switch
            {
                JsonArray many => many.ToList(),
                JsonValue one => [one],
                _ => Array.Empty<JsonNode?>(),
            };

            foreach (var file in files)
            {
                if (file is JsonValue value && value.TryGetValue<string>(out var pattern)
                    && IndexExtraEntry.FilesProblem(pattern, key) is { } problem)
                    yield return problem;
            }
        }
    }

    /// <summary>"No line is called "x". The project has: a, b." — with a suggestion when one is close.</summary>
    internal static string Unknown(string what, string name, IEnumerable<string> known, string section)
        => StoryChecks.UnknownName(what, name, known, section);

    private static void Check(
        JsonObject partial,
        string? prefix,
        Func<ConfigKey, bool> allowed,
        List<string> problems,
        Func<string, ConfigKey, string> refused,
        Func<string, string> unknown,
        string? skip)
    {
        foreach (var (name, value) in partial)
        {
            if (prefix is null && (name == "$schema" || (skip is not null && string.Equals(name, skip, StringComparison.OrdinalIgnoreCase))))
                continue;

            var path = prefix is null ? name : $"{prefix}.{name}";
            var key = ConfigKeys.Find(path);

            if (key is null)
            {
                problems.Add(unknown(path) + ConfigKeys.DidYouMean(ConfigKeys.Suggest(path)));
                continue;
            }

            // A section is judged setting by setting — "look" in a variant may hold "watermark" and not
            // "highlight" — and looked into even when all of it is allowed, for a misspelt key inside.
            if (value is JsonObject inner && key.Shape is ConfigKeyShape.Section or ConfigKeyShape.Map
                && (allowed(key) || ConfigKeys.Below(key).Any(allowed)))
            {
                Check(inner, path, allowed, problems, refused, unknown, skip: null);
                continue;
            }

            if (!ConfigKeys.Holds(key, allowed))
                problems.Add(refused(path, key));
        }
    }

    private static string ReachWords(ConfigKey key) => StoryChecks.ReachWords(key.Reach);
}

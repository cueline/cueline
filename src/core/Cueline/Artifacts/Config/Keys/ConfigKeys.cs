using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Cueline.Artifacts;

/// <summary>
/// Every key of <c>cueline.json</c>, and the one table that says which of them may differ per film,
/// per line or per variant.
/// <para>
/// The keys are taken from <see cref="ProjectConfig"/> itself, through the same System.Text.Json
/// contract that reads the file, so a setting added there is known here at once. Which layer may
/// change it is not something the type can say, so it is said once, in <see cref="Rules"/>, and read
/// by everything that has to know: <see cref="ConfigLayers"/>, <c>cueline doctor</c>, the analyzer.
/// A test holds the table to the keys: every key is covered by a row.
/// </para>
/// </summary>
internal static class ConfigKeys
{
    /// <summary>
    /// Which keys reach how far, and when each is read. The longest prefix that matches a key decides.
    /// <para>
    /// Recording keys are everything the run reads — the narration (its length is what a step waits
    /// for), the picture, how the target is shown, what is covered. Cut keys are only what the cut
    /// lays on a finished recording, so a variant can be cut again without recording. Project keys
    /// are where things are kept and what is about the project as a whole.
    /// </para>
    /// </summary>
    public static IReadOnlyList<ConfigKeyRule> Rules { get; } =
    [
        new("languages", SettingReach.Film, SettingStage.Record),
        new("voices", SettingReach.Film, SettingStage.Record),
        new("engines", SettingReach.Film, SettingStage.Record),
        new("secretsId", SettingReach.Project, SettingStage.None),
        new("pronounce", SettingReach.Film, SettingStage.Record),
        new("lexicon", SettingReach.Film, SettingStage.Record),
        new("lexiconFiles", SettingReach.Film, SettingStage.Record),
        new("cast", SettingReach.Film, SettingStage.Record),
        new("elevenlabs", SettingReach.Film, SettingStage.Record),
        new("wordTimings", SettingReach.Film, SettingStage.Record),
        new("paragraphPauseMs", SettingReach.Film, SettingStage.Record),
        new("markAiNarration", SettingReach.Film, SettingStage.Cut),
        new("cacheDirectory", SettingReach.Project, SettingStage.None),
        new("paths", SettingReach.Film, SettingStage.Record),
        new("paths.cache", SettingReach.Project, SettingStage.None),
        new("paths.films", SettingReach.Film, SettingStage.Cut),
        new("paths.film", SettingReach.Film, SettingStage.Cut),
        new("cache", SettingReach.Project, SettingStage.None),
        new("url", SettingReach.Film, SettingStage.Record),
        new("capture", SettingReach.Film, SettingStage.Record),
        new("look", SettingReach.Film, SettingStage.Cut),
        new("look.highlight", SettingReach.Film, SettingStage.Record),
        new("look.scroll", SettingReach.Film, SettingStage.Record),
        new("look.timing", SettingReach.Film, SettingStage.Record),
        new("look.click", SettingReach.Film, SettingStage.Record),
        new("look.outline", SettingReach.Film, SettingStage.Record),
        new("look.redact", SettingReach.Film, SettingStage.Record),
        new("encoding", SettingReach.Film, SettingStage.Cut),
        new("guide", SettingReach.Film, SettingStage.Cut),
        new("subtitles", SettingReach.Film, SettingStage.Cut),
        new("desktop", SettingReach.Film, SettingStage.Record),
        new("desktop.requireScale100", SettingReach.Project, SettingStage.None),
        new("isolation", SettingReach.Film, SettingStage.Record),
        new("sandbox", SettingReach.Film, SettingStage.Record),
        new("sandbox.folders", SettingReach.Project, SettingStage.None),
        new("sandbox.env", SettingReach.Project, SettingStage.None),
        new("sandbox.betweenStories", SettingReach.Project, SettingStage.None),
        new("test", SettingReach.Film, SettingStage.Record),
        new("lines", SettingReach.Project, SettingStage.None),
        new("variants", SettingReach.Project, SettingStage.None),
        new("project", SettingReach.Project, SettingStage.None),
        new("requires", SettingReach.Project, SettingStage.None),
        new("brand", SettingReach.Project, SettingStage.None),
        new("index", SettingReach.Project, SettingStage.None),
        new("index.title", SettingReach.Line, SettingStage.None),
        new("index.intro", SettingReach.Line, SettingStage.None),
        new("index.show", SettingReach.Line, SettingStage.None),
        new("index.extra", SettingReach.Line, SettingStage.None),
        new("meta", SettingReach.Line, SettingStage.None),
    ];

    private static readonly JsonSerializerOptions Contract = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    private static readonly Lazy<IReadOnlyList<ConfigKey>> Walked = new(Walk);

    private static readonly Lazy<IReadOnlyList<SettingKey>> Shared = new(
        () => [.. All.Select(k => new SettingKey(k.Path, k.Kind, k.Reach))]);

    /// <summary>Every key the file can hold, as a dotted path; a map's own keys are <c>*</c>.</summary>
    public static IReadOnlyList<ConfigKey> All => Walked.Value;

    /// <summary>
    /// The key a dotted path written in a file or an attribute names — <c>voices.pl.voice</c> is
    /// <c>voices.*.voice</c> — compared without regard to case, as the file is read; <c>null</c> when
    /// it names none.
    /// </summary>
    public static ConfigKey? Find(string dotted)
    {
        ArgumentNullException.ThrowIfNull(dotted);

        var path = SettingPaths.Find(All.Select(k => k.Path), dotted);

        return path is null ? null : All.First(k => k.Path == path);
    }

    /// <summary>
    /// Every key as the checks shared with the build-time analyzer see it — its path, how a value
    /// written as text is read, how far it reaches. See <c>StoryChecks</c>.
    /// </summary>
    public static IReadOnlyList<SettingKey> Settings => Shared.Value;

    /// <summary>Every key below <paramref name="key"/>: a section's settings, a map's entries.</summary>
    public static IEnumerable<ConfigKey> Below(ConfigKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        return All.Where(k => k.Path.StartsWith(key.Path + ".", StringComparison.Ordinal));
    }

    /// <summary>Whether <paramref name="allowed"/> holds for a key and for every key below it.</summary>
    public static bool Holds(ConfigKey key, Func<ConfigKey, bool> allowed)
    {
        ArgumentNullException.ThrowIfNull(allowed);

        return allowed(key) && Below(key).All(allowed);
    }

    /// <summary>The row of <see cref="Rules"/> that decides a key: the longest prefix of it.</summary>
    /// <exception cref="InvalidOperationException">No row covers the key — a setting added without a row.</exception>
    public static ConfigKeyRule RuleFor(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return Rules
            .Where(r => path == r.Prefix || path.StartsWith(r.Prefix + ".", StringComparison.Ordinal))
            .MaxBy(r => r.Prefix.Length)
            ?? throw new InvalidOperationException(
                $"No row of {nameof(ConfigKeys)}.{nameof(Rules)} says how far \"{path}\" reaches. Add one.");
    }

    /// <summary>
    /// The key a misspelt path most likely meant — <c>look.higlight</c> is <c>look.highlight</c> — or
    /// <c>null</c> when none is close.
    /// </summary>
    public static string? Suggest(string dotted)
    {
        ArgumentNullException.ThrowIfNull(dotted);

        return SettingPaths.Suggest(All.Select(k => k.Path), dotted);
    }

    /// <summary>
    /// The candidate a misspelt name most likely meant, by edit distance without regard to case, or
    /// <c>null</c> when none is within a few letters of it.
    /// </summary>
    public static string? Closest(string name, IEnumerable<string> candidates)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(candidates);

        return SettingPaths.Closest(name, candidates);
    }

    /// <summary>" Did you mean "x"?" for a close candidate, and nothing otherwise — the tail of an error message.</summary>
    public static string DidYouMean(string? suggestion) => SettingPaths.DidYouMean(suggestion);

    private static List<ConfigKey> Walk()
    {
        var keys = new List<ConfigKey>();

        Walk(typeof(ProjectConfig), prefix: null, keys, []);

        return keys;
    }

    private static void Walk(Type type, string? prefix, List<ConfigKey> keys, HashSet<Type> seen)
    {
        var info = Contract.GetTypeInfo(type);

        switch (info.Kind)
        {
            case JsonTypeInfoKind.Object when seen.Add(type):
                foreach (var property in info.Properties.Where(p => p.Set is not null || p.AssociatedParameter is not null))
                {
                    var path = prefix is null ? property.Name : $"{prefix}.{property.Name}";
                    var propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

                    keys.Add(Key(path, propertyType));
                    Walk(propertyType, path, keys, seen);
                }

                seen.Remove(type);
                break;

            case JsonTypeInfoKind.Dictionary:
                var element = Nullable.GetUnderlyingType(info.ElementType!) ?? info.ElementType!;
                var each = $"{prefix}.*";

                keys.Add(Key(each, element));
                Walk(element, each, keys, seen);
                break;
        }
    }

    private static ConfigKey Key(string path, Type type)
    {
        var rule = RuleFor(path);
        var shape = typeof(JsonNode).IsAssignableFrom(type) || type == typeof(JsonElement)
            ? ConfigKeyShape.Raw
            : Contract.GetTypeInfo(type).Kind switch
            {
                JsonTypeInfoKind.Object => ConfigKeyShape.Section,
                JsonTypeInfoKind.Dictionary => ConfigKeyShape.Map,
                _ => ConfigKeyShape.Value,
            };

        return new ConfigKey(path, type, shape, rule.Reach, rule.Stage);
    }
}

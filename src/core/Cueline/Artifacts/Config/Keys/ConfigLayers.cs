using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cueline.Artifacts;

/// <summary>
/// Lays one piece of <c>cueline.json</c> over another — the one mechanism behind lines, a story's own
/// settings and variants.
/// <para>
/// In this order: <c>cueline.json</c>, then <c>lines[line]</c>, then the story's
/// <c>[CuelineSetting]</c>s, then <c>variants[variant]</c>. Each layer changes only what it names:
/// objects are merged key by key, all the way down; a list or a value replaces what was there; and
/// an explicit <c>null</c> switches what was there off (<c>"watermark": null</c>).
/// </para>
/// <para>
/// On JSON rather than on <see cref="ProjectConfig"/>, because only the JSON can tell a key left out
/// from a key set to its default — and "left out" is what lets a layer change one thing and keep the rest.
/// </para>
/// </summary>
internal static partial class ConfigLayers
{
    /// <summary>The key that marks a project's default line, inside <c>lines</c>.</summary>
    public const string DefaultKey = "default";

    /// <summary>How the file is parsed: keys without regard to case, as <see cref="ProjectConfig.Load"/> reads them.</summary>
    public static JsonNodeOptions NodeOptions { get; } = new() { PropertyNameCaseInsensitive = true };

    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>An empty object that compares keys the way the file is read.</summary>
    public static JsonObject NewObject() => new(NodeOptions);

    /// <summary>The file as JSON — comments and trailing commas allowed — or <c>null</c> when there is none.</summary>
    /// <exception cref="ProjectConfigException">It is not valid JSON, or not an object.</exception>
    public static JsonObject? Read(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (!File.Exists(path))
            return null;

        return Parse(File.ReadAllText(path), $"'{path}'");
    }

    /// <summary>Parses the text of a <c>cueline.json</c>.</summary>
    /// <param name="json">The text.</param>
    /// <param name="what">What it is, for a message: the file's path.</param>
    /// <exception cref="ProjectConfigException">It is not valid JSON, or not an object.</exception>
    public static JsonObject Parse(string json, string what = ProjectConfig.FileName)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            return JsonNode.Parse(json, NodeOptions, Lenient) as JsonObject
                ?? throw new ProjectConfigException($"{what} is not a JSON object.");
        }
        catch (JsonException ex)
        {
            throw new ProjectConfigException($"{what} is not valid JSON: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Lays <paramref name="overlay"/> over <paramref name="target"/>, in place: objects merged key by
    /// key, anything else — a list, a value, <c>null</c> — replacing what was there.
    /// </summary>
    /// <returns><paramref name="target"/>.</returns>
    public static JsonObject Merge(JsonObject target, JsonObject? overlay)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (overlay is null)
            return target;

        foreach (var (name, value) in overlay)
        {
            var existing = Property(target, name);

            if (value is JsonObject inner && existing is { Value: JsonObject below })
            {
                Merge(below, inner);
                continue;
            }

            Replace(target, existing, name, Copy(value));
        }

        return target;
    }

    /// <summary>
    /// The file with everything in <paramref name="scope"/> laid over it, or <c>null</c> when there was
    /// nothing to lay — no line, no setting, no variant — so the file reads as it is written.
    /// </summary>
    /// <param name="file">The file, as <see cref="Read"/> parses it. Not changed.</param>
    /// <param name="scope">What to lay over it.</param>
    /// <exception cref="ProjectConfigException">An unknown line or variant, or a key a layer may not change.</exception>
    public static JsonObject? Layer(JsonObject file, ConfigScope scope)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(scope);

        var layered = (JsonObject)Copy(file)!;
        var laid = false;

        var lines = Section(file, "lines");
        var line = FilmLines.Resolve(lines, scope.Line);

        if (line is not null)
        {
            var overlay = lines[line];

            Throw(CheckLine(line, overlay));

            var copy = (JsonObject)Copy(overlay)!;

            if (Property(copy, DefaultKey) is { } marker)
                copy.Remove(marker.Key);

            Merge(layered, copy);
            laid = true;
        }

        foreach (var (key, value) in scope.Settings ?? new Dictionary<string, string?>())
        {
            Set(layered, key, ParseSetting(key, value));
            laid = true;
        }

        if (scope.Variant is { } variant)
        {
            var variants = Section(file, "variants");

            if (!variants.TryGetValue(variant, out var overlay))
                throw new ProjectConfigException(Unknown("variant", variant, variants.Keys, "variants"));

            Throw(CheckVariant(variant, overlay));
            Merge(layered, overlay);
            laid = true;
        }

        return laid ? layered : null;
    }

    /// <summary>
    /// A section of named objects — <c>lines</c>, <c>variants</c> — by name; empty when the file has none.
    /// </summary>
    /// <exception cref="ProjectConfigException">The section, or one of its entries, is not an object.</exception>
    public static IReadOnlyDictionary<string, JsonObject> Section(JsonObject file, string name)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(name);

        var entries = new Dictionary<string, JsonObject>(StringComparer.Ordinal);

        switch (Property(file, name)?.Value)
        {
            case null:
                return entries;

            case JsonObject section:
                foreach (var (entry, value) in section)
                {
                    entries[entry] = value as JsonObject
                        ?? throw new ProjectConfigException(
                            $"\"{name}.{entry}\" in cueline.json is an object: the settings that differ, as cueline.json writes them.");
                }

                return entries;

            default:
                throw new ProjectConfigException(
                    $"\"{name}\" in cueline.json is an object: a name, then the settings that differ.");
        }
    }


    private static void Throw(IReadOnlyList<string> problems)
    {
        if (problems.Count > 0)
            throw new ProjectConfigException(string.Join(Environment.NewLine, problems));
    }

    private static KeyValuePair<string, JsonNode?>? Property(JsonObject node, string name)
    {
        foreach (var property in node)
        {
            if (string.Equals(property.Key, name, StringComparison.OrdinalIgnoreCase))
                return property;
        }

        return null;
    }

    /// <summary>Puts <paramref name="value"/> in place of <paramref name="existing"/>, under the name the file already uses for it.</summary>
    private static void Replace(JsonObject node, KeyValuePair<string, JsonNode?>? existing, string name, JsonNode? value)
    {
        if (existing is { } found)
            node.Remove(found.Key);

        node[existing?.Key ?? name] = value;
    }

    private static JsonNode? Copy(JsonNode? node)
        => node is null ? null : JsonNode.Parse(node.ToJsonString(), NodeOptions);
}

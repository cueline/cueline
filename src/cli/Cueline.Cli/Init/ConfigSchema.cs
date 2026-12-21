using System.Reflection;
using System.Text.Json;

namespace Cueline.Cli;

/// <summary>
/// The JSON schema of <c>cueline.json</c>: what an editor reads to suggest keys, list the values a
/// key takes and explain each one on hover.
/// <para>
/// One file, <c>docs/schema/cueline.schema.json</c>, served from the project's site at
/// <see cref="Url"/> and embedded here from the same path — so the copy the tool carries and the
/// copy editors download cannot drift apart. A test holds it to <c>ProjectConfig</c> both ways: a
/// key the code reads and the schema lacks fails, and so does a key the schema lists and nothing reads.
/// </para>
/// </summary>
internal static class ConfigSchema
{
    /// <summary>Where editors fetch the schema from; what <c>cueline init</c> writes as <c>"$schema"</c>.</summary>
    public const string Url = "https://cueline.maybesolutions.com/docs/schema/cueline.schema.json";

    /// <summary>The name the schema is embedded under.</summary>
    public const string ResourceName = "cueline.schema.json";

    /// <summary>The key that points an editor at the schema. Cueline itself never reads it.</summary>
    public const string SchemaKey = "$schema";

    /// <summary>The schema's own text, as the tool carries it.</summary>
    public static string Text { get; } = Load();

    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// Every key the schema describes, as a dotted path. A map whose keys are the project's own —
    /// languages under <c>"voices"</c>, engines under <c>"engines"</c> — is written <c>*</c>:
    /// <c>voices.*.engine</c>. <see cref="SchemaKey"/> is left out, because nothing reads it.
    /// </summary>
    public static IReadOnlySet<string> Keys() => new SortedSet<string>(Nodes().Keys, StringComparer.Ordinal);

    /// <summary>
    /// What the schema says about each key in <see cref="Keys"/>, with every <c>"$ref"</c> followed:
    /// its description, type, default and allowed values.
    /// </summary>
    public static IReadOnlyDictionary<string, JsonElement> Nodes()
    {
        using var schema = JsonDocument.Parse(Text, Lenient);
        var nodes = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        Collect(schema.RootElement, schema.RootElement, prefix: null, nodes);
        nodes.Remove(SchemaKey);

        return nodes;
    }

    /// <summary>
    /// The keys in a <c>cueline.json</c> that the schema does not describe, as dotted paths — almost
    /// always a typo, and one that would otherwise be ignored without a word: <c>"higlight"</c> leaves
    /// every film dimmed and nothing says why. Compared without regard to case, the way the file is read.
    /// </summary>
    public static IReadOnlyList<string> UnknownKeys(string json)
    {
        using var schema = JsonDocument.Parse(Text, Lenient);
        using var config = JsonDocument.Parse(json, Lenient);
        var unknown = new List<string>();

        Check(config.RootElement, schema.RootElement, schema.RootElement, prefix: null, unknown);

        return unknown;
    }

    private static void Collect(JsonElement root, JsonElement node, string? prefix, Dictionary<string, JsonElement> nodes)
    {
        node = Resolve(root, node);

        // Keys described only inside a combinator would be invisible to this walk — and so to the
        // guard test and to doctor. The schema does not do that; this makes sure it never starts to.
        foreach (var combinator in new[] { "anyOf", "oneOf", "allOf", "then", "else" })
        {
            if (!node.TryGetProperty(combinator, out var branches))
                continue;

            foreach (var branch in branches.ValueKind == JsonValueKind.Array ? [.. branches.EnumerateArray()] : new[] { branches })
            {
                var resolved = Resolve(root, branch);

                if (resolved.ValueKind == JsonValueKind.Object
                    && (resolved.TryGetProperty("properties", out _) || resolved.TryGetProperty("additionalProperties", out var inner) && inner.ValueKind == JsonValueKind.Object))
                    throw new InvalidOperationException(
                        $"The schema describes keys of \"{prefix}\" inside \"{combinator}\"; describe them in \"properties\" instead.");
            }
        }

        if (node.TryGetProperty("properties", out var properties))
        {
            foreach (var property in properties.EnumerateObject())
            {
                var path = Join(prefix, property.Name);

                nodes[path] = Resolve(root, property.Value).Clone();
                Collect(root, property.Value, path, nodes);
            }
        }

        if (node.TryGetProperty("additionalProperties", out var map) && map.ValueKind == JsonValueKind.Object)
        {
            var path = Join(prefix, "*");

            nodes[path] = Resolve(root, map).Clone();
            Collect(root, map, path, nodes);
        }

        // The items of a list have no name of their own: their keys sit under the list's.
        if (node.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Object)
            Collect(root, items, prefix, nodes);
    }

    private static void Check(JsonElement value, JsonElement root, JsonElement node, string? prefix, List<string> unknown)
    {
        node = Resolve(root, node);

        if (value.ValueKind == JsonValueKind.Array
            && node.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Object)
        {
            foreach (var item in value.EnumerateArray())
                Check(item, root, items, prefix, unknown);

            return;
        }

        if (value.ValueKind != JsonValueKind.Object)
            return;

        var properties = node.TryGetProperty("properties", out var found) ? found : (JsonElement?)null;
        var map = node.TryGetProperty("additionalProperties", out var additional) && additional.ValueKind == JsonValueKind.Object
            ? additional
            : (JsonElement?)null;

        // A value the schema says nothing about the shape of is not this check's business.
        if (properties is null && map is null)
            return;

        foreach (var property in value.EnumerateObject())
        {
            if (prefix is not null || property.Name != SchemaKey)
                CheckProperty(property, root, properties, map, prefix, unknown);
        }
    }

    /// <summary>One property, against its own description, the map's, or neither: then it is unknown.</summary>
    private static void CheckProperty(
        JsonProperty property, JsonElement root, JsonElement? properties, JsonElement? map, string? prefix, List<string> unknown)
    {
        var path = Join(prefix, property.Name);

        if (properties is { } named && Find(named, property.Name) is { } described)
            Check(property.Value, root, described, path, unknown);
        else if (map is { } each)
            Check(property.Value, root, each, path, unknown);
        else
            unknown.Add(path);
    }

    private static JsonElement? Find(JsonElement properties, string name)
    {
        foreach (var property in properties.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                return property.Value;
        }

        return null;
    }

    /// <summary>Follows a <c>"$ref": "#/definitions/..."</c> — the only kind this schema uses.</summary>
    private static JsonElement Resolve(JsonElement root, JsonElement node)
    {
        while (node.ValueKind == JsonValueKind.Object && node.TryGetProperty("$ref", out var reference))
        {
            var target = root;

            foreach (var part in reference.GetString()!.TrimStart('#').Split('/', StringSplitOptions.RemoveEmptyEntries))
                target = target.GetProperty(part);

            node = target;
        }

        return node;
    }

    private static string Join(string? prefix, string name) => prefix is null ? name : $"{prefix}.{name}";

    private static string Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The schema '{ResourceName}' is not embedded in the tool.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cueline.Artifacts;

/// <summary>
/// The <c>"meta"</c> declarations one story is checked against: the file's, with its line's
/// <c>"meta"</c> laid over them field by field —
/// <c>"lines": { "internals": { "meta": { "category": { "required": false } } } }</c> changes only
/// <c>required</c>, and <c>"category": null</c> takes the declaration away for that line.
/// </summary>
internal static class MetaDeclarations
{
    /// <summary>The declarations for a story of <paramref name="line"/>, by name.</summary>
    /// <param name="config">The project's settings, as <see cref="ProjectConfig.Load"/> reads them.</param>
    /// <param name="line">The line the story is in, resolved (see <see cref="FilmLines.Resolve(ProjectConfig, string?)"/>), or <c>null</c> for none.</param>
    public static IReadOnlyDictionary<string, MetaDeclaration> For(ProjectConfig config, string? line)
    {
        ArgumentNullException.ThrowIfNull(config);

        var declared = FromFile(config);

        if (line is null || !config.Lines.TryGetValue(line, out var overlay) || Property(overlay, "meta") is not JsonObject meta)
            return declared;

        foreach (var (name, node) in meta)
        {
            var existing = declared.Keys.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));

            if (node is JsonObject fields)
                declared[existing ?? name] = LaidOver(existing is null ? new MetaDeclaration(name) : declared[existing], fields);
            else if (existing is not null)
                declared.Remove(existing);
        }

        return declared;
    }

    /// <summary>The declarations in the file's own <c>"meta"</c>.</summary>
    private static Dictionary<string, MetaDeclaration> FromFile(ProjectConfig config)
    {
        var declared = new Dictionary<string, MetaDeclaration>(StringComparer.Ordinal);

        foreach (var (name, entry) in config.Meta)
        {
            // "name": null in the file declares nothing, as it does in a line.
            if (entry is null)
                continue;

            declared[name] = new MetaDeclaration(
                name,
                entry.Required,
                entry.Type,
                entry.Default is { } value ? Text(value) : null,
                [.. entry.Values.Select(v => Text(v) ?? string.Empty)]);
        }

        return declared;
    }

    /// <summary>A declaration with the fields a line writes laid over it; a field the line leaves out stays.</summary>
    private static MetaDeclaration LaidOver(MetaDeclaration declaration, JsonObject fields)
    {
        var @default = Property(fields, "default", out var hasDefault);

        return declaration.With(
            required: Property(fields, "required") is { } required && required.GetValueKind() is JsonValueKind.True or JsonValueKind.False
                ? required.GetValue<bool>()
                : null,
            type: Property(fields, "type") is JsonValue type && type.GetValueKind() == JsonValueKind.String ? type.GetValue<string>() : null,
            setDefault: hasDefault,
            @default: @default is null ? null : Text(@default),
            values: Property(fields, "values") is JsonArray values ? [.. values.Select(v => v is null ? string.Empty : Text(v) ?? string.Empty)] : null);
    }

    /// <summary>
    /// A JSON value as the text <c>[CuelineMeta]</c> would hold: a string as it is, a number as written,
    /// <c>true</c> or <c>false</c>; <c>null</c> for JSON's null.
    /// </summary>
    public static string? Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => value.GetRawText(),
    };

    private static string? Text(JsonNode value) => value.GetValueKind() switch
    {
        JsonValueKind.String => value.GetValue<string>(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Number => value.ToJsonString(),
        _ => value.ToJsonString(),
    };

    private static JsonNode? Property(JsonObject node, string name) => Property(node, name, out _);

    private static JsonNode? Property(JsonObject node, string name, out bool found)
    {
        foreach (var (key, value) in node)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                found = true;

                return value;
            }
        }

        found = false;

        return null;
    }
}

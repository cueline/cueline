using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Artifacts;

using ModelContextProtocol;

namespace Cueline.Cli.Mcp;

/// <summary>
/// Changes one top-level key of <c>cueline.json</c> and leaves the rest of the file — its comments,
/// order and spacing — as the person or <c>cueline init</c> wrote it.
/// <para>
/// Why not parse and write the whole file: the file <c>cueline init</c> writes explains itself in
/// comments, and a parser drops them. Only the value being changed is written anew.
/// </para>
/// </summary>
internal static class ConfigEdit
{
    private static readonly JsonSerializerOptions Written = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonReaderOptions Reading = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Lays <paramref name="patch"/> over the object at <paramref name="key"/>, key by key, all the way down.</summary>
    public static string Merge(string text, string key, JsonObject patch)
    {
        var merged = Get(text, key) as JsonObject ?? [];

        Lay(merged, patch);

        return Set(text, key, merged);
    }

    /// <summary>The value at a top-level key, or <c>null</c>.</summary>
    public static JsonNode? Get(string text, string key)
        => JsonNode.Parse(text, ConfigLayers.NodeOptions, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
            is JsonObject root && root.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase)).Value is { } found
            ? found.DeepClone()
            : null;

    /// <summary>Puts <paramref name="value"/> at a top-level key: in place of the old value, or after the last key.</summary>
    public static string Set(string text, string key, JsonNode value)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes, Reading);
        var written = Indented(value);

        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            throw new McpException("cueline.json does not hold an object.");

        var afterStart = (int)reader.BytesConsumed;
        var lastEnd = -1;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject && reader.CurrentDepth == 0)
                break;

            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1)
                continue;

            var name = reader.GetString();

            reader.Read();
            var start = (int)reader.TokenStartIndex;

            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
                reader.Skip();

            var end = (int)reader.BytesConsumed;

            if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
                return Splice(bytes, start, end, written);

            lastEnd = end;
        }

        return lastEnd < 0
            ? Splice(bytes, afterStart, afterStart, $"\n  {JsonSerializer.Serialize(key)}: {written}\n")
            : Splice(bytes, lastEnd, lastEnd, $",\n\n  {JsonSerializer.Serialize(key)}: {written}");
    }

    private static void Lay(JsonObject over, JsonObject patch)
    {
        foreach (var (name, value) in patch.ToList())
        {
            var existing = over.FirstOrDefault(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase));

            if (value is JsonObject inner && existing.Value is JsonObject held)
            {
                Lay(held, inner);
                continue;
            }

            if (existing.Key is not null)
                over.Remove(existing.Key);

            over[name] = value?.DeepClone();
        }
    }

    /// <summary>A value as it sits one level into the file: indented two spaces past its key.</summary>
    private static string Indented(JsonNode value)
        => value.ToJsonString(Written).ReplaceLineEndings("\n").Replace("\n", "\n  ", StringComparison.Ordinal);

    private static string Splice(byte[] bytes, int start, int end, string with)
        => Encoding.UTF8.GetString(bytes, 0, start) + with + Encoding.UTF8.GetString(bytes, end, bytes.Length - end);
}

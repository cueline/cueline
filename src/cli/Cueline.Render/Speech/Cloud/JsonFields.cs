using System.Text.Json;

namespace Cueline.Render.Speech;

/// <summary>Reading fields out of the JSON a speech service answers with.</summary>
internal static class JsonFields
{
    /// <summary>The text of a string field, or an empty string when it is missing or not a string.</summary>
    public static string Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;
}

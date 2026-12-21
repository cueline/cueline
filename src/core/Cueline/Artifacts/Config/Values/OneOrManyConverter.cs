using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>Reads a list of strings written either as one string or as a list of them.</summary>
internal sealed class OneOrManyConverter : JsonConverter<string[]>
{
    /// <inheritdoc />
    public override string[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return [];

            case JsonTokenType.String:
                return [reader.GetString()!];

            case JsonTokenType.StartArray:
                var items = new List<string>();

                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    items.Add(reader.TokenType == JsonTokenType.String
                        ? reader.GetString()!
                        : throw new JsonException("A list of names holds strings only."));
                }

                return [.. items];

            default:
                throw new JsonException("This is a name, or a list of names: \"*.pdf\" or [\"*.pdf\", \"*.docx\"].");
        }
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, string[] value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        writer.WriteStartArray();

        foreach (var item in value)
            writer.WriteStringValue(item);

        writer.WriteEndArray();
    }
}

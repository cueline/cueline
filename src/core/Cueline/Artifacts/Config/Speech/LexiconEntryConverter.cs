using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cueline.Artifacts;

/// <summary>Reads a lexicon entry written either as a string (what to say) or as a whole entry.</summary>
internal sealed class LexiconEntryConverter : JsonConverter<LexiconEntry>
{
    /// <inheritdoc />
    public override LexiconEntry Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return new LexiconEntry { Say = reader.GetString() };

        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("A lexicon entry is a string (what to say) or an object with \"say\", \"ipa\", \"spell\", \"lang\", \"forms\" or \"matchCase\".");

        using var document = JsonDocument.ParseValue(ref reader);
        var entry = new LexiconEntry();

        foreach (var property in document.RootElement.EnumerateObject())
        {
            entry = property.Name.ToLowerInvariant() switch
            {
                "say" => entry with { Say = Text(property.Value, "say") },
                "ipa" => entry with { Ipa = Text(property.Value, "ipa") },
                "lang" => entry with { Lang = Text(property.Value, "lang") },
                "spell" => entry with { Spell = Flag(property.Value, "spell") },
                "matchcase" => entry with { MatchCase = Flag(property.Value, "matchCase") },
                "forms" => entry with { Forms = Forms(property.Value) },
                _ => entry,
            };
        }

        return entry;
    }

    private static bool Flag(JsonElement value, string name) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False or JsonValueKind.Null => false,
        _ => throw new JsonException($"\"{name}\" in a lexicon entry is true or false."),
    };

    private static Dictionary<string, LexiconForm>? Forms(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Null)
            return null;

        if (value.ValueKind != JsonValueKind.Object)
            throw new JsonException("\"forms\" in a lexicon entry is an object: the inflected form, then what to say, or { \"say\", \"ipa\" }.");

        var forms = new Dictionary<string, LexiconForm>(StringComparer.Ordinal);

        foreach (var form in value.EnumerateObject())
        {
            if (!forms.TryAdd(form.Name, Form(form.Value, $"forms.{form.Name}")))
                throw new JsonException($"\"forms\" in a lexicon entry lists '{form.Name}' twice.");
        }

        return forms;
    }

    /// <summary>A form is a string (what to say) or an object with <c>say</c> and <c>ipa</c>.</summary>
    private static LexiconForm Form(JsonElement value, string name)
    {
        if (value.ValueKind == JsonValueKind.String)
            return LexiconForm.FromSay(value.GetString()!);

        if (value.ValueKind != JsonValueKind.Object)
            throw new JsonException($"\"{name}\" in a lexicon entry is what to say, as a string, or an object with \"say\" and \"ipa\".");

        var form = new LexiconForm();

        foreach (var property in value.EnumerateObject())
        {
            form = property.Name.ToLowerInvariant() switch
            {
                "say" => form with { Say = Text(property.Value, $"{name}.say") },
                "ipa" => form with { Ipa = Text(property.Value, $"{name}.ipa") },
                _ => form,
            };
        }

        return form;
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, LexiconEntry value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        writer.WriteStartObject();

        if (value.Say is not null)
            writer.WriteString("say", value.Say);

        if (value.Ipa is not null)
            writer.WriteString("ipa", value.Ipa);

        if (value.Spell)
            writer.WriteBoolean("spell", true);

        if (value.Lang is not null)
            writer.WriteString("lang", value.Lang);

        if (value.MatchCase)
            writer.WriteBoolean("matchCase", true);

        if (value.Forms is not null)
        {
            writer.WriteStartObject("forms");

            foreach (var (written, form) in value.Forms)
            {
                if (form.Ipa is null && form.Say is not null)
                {
                    writer.WriteString(written, form.Say);
                    continue;
                }

                writer.WriteStartObject(written);

                if (form.Say is not null)
                    writer.WriteString("say", form.Say);

                if (form.Ipa is not null)
                    writer.WriteString("ipa", form.Ipa);

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }

    private static string? Text(JsonElement value, string name) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Null => null,
        _ => throw new JsonException($"\"{name}\" in a lexicon entry is a string."),
    };
}

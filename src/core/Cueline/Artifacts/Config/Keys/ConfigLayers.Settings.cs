using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cueline.Artifacts;

internal static partial class ConfigLayers
{
    /// <summary>
    /// What a <c>[CuelineSetting(key, value)]</c> sets, as JSON: the value read the way the key is —
    /// a number, <c>true</c> or <c>false</c>, an object or a list written as JSON, anything else as the
    /// text itself. A <c>null</c> value switches the setting off.
    /// </summary>
    /// <exception cref="ProjectConfigException">An unknown key, one a story may not set, or a value the key cannot take.</exception>
    public static JsonNode? ParseSetting(string key, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);

        // The same check the build-time analyzer runs (CUE010, CUE011), so a story is told the same
        // thing whether its project builds with the analyzer or not.
        if (StoryChecks.Setting(ConfigKeys.Settings, key, value, out var found) is { } problem)
            throw new ProjectConfigException($"[CuelineSetting(\"{key}\", ...)]: {problem.Message}");

        if (value is null)
            return null;

        switch (found!.Kind)
        {
            case SettingKind.Text:
                return JsonValue.Create(value);

            case SettingKind.Switch:
                return JsonValue.Create(bool.Parse(value.Trim()));

            case SettingKind.Number:
                var number = decimal.Parse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);

                return JsonNode.Parse(number.ToString(CultureInfo.InvariantCulture), NodeOptions);
        }

        try
        {
            return JsonNode.Parse(value, NodeOptions, Lenient);
        }
        catch (JsonException ex)
        {
            throw new ProjectConfigException(
                $"[CuelineSetting(\"{key}\", ...)]: {StoryChecks.NotJson(key, value, ex.Message).Message}", ex);
        }
    }

    /// <summary>
    /// Sets one dotted key in <paramref name="target"/>, making the objects on the way to it:
    /// <c>look.watermark.opacity</c>. Keys are found without regard to case.
    /// </summary>
    public static void Set(JsonObject target, string key, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(key);

        var parts = key.Split('.');
        var at = target;

        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (Property(at, parts[i]) is { Value: JsonObject inner })
            {
                at = inner;
                continue;
            }

            var made = NewObject();

            if (Property(at, parts[i]) is { } replaced)
                at.Remove(replaced.Key);

            at[parts[i]] = made;
            at = made;
        }

        var last = parts[^1];
        Replace(at, Property(at, last), last, value);
    }
}

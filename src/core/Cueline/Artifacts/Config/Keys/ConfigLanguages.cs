namespace Cueline.Artifacts;

/// <summary>
/// Puts every language <c>cueline.json</c> names in its canonical form (<see cref="LanguageCode"/>) as
/// the file is read: the <c>"languages"</c> list, and every key that is a language — voices, lexicon,
/// cast, pronounce and the per-language texts of the look and the index. Written in any spelling, a
/// language is then one string everywhere a run compares it.
/// </summary>
internal static class ConfigLanguages
{
    /// <summary>The key of <c>"pronounce"</c> that stands for every other language; not a language itself.</summary>
    private const string DefaultKey = "default";

    /// <summary>
    /// <paramref name="config"/> with its languages in canonical form, each once. The dictionaries are
    /// the ones just read, so their keys are rewritten in place.
    /// </summary>
    /// <exception cref="ProjectConfigException">A language that is not a language code, or one written twice in two spellings.</exception>
    public static ProjectConfig Canonical(ProjectConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var languages = new List<string>(config.Languages.Length);

        foreach (var language in config.Languages)
        {
            var canonical = Code(language, "\"languages\"", $"lists '{language}'");

            if (!languages.Contains(canonical, StringComparer.Ordinal))
                languages.Add(canonical);
        }

        Keys(config.Voices, "voices");
        Keys(config.Lexicon, "lexicon");

        foreach (var (role, voices) in config.Cast)
            Keys(voices, $"cast.{role}");

        foreach (var (token, said) in config.Pronounce)
            Keys(said, $"pronounce.{token}", DefaultKey);

        var look = config.Look;

        Keys(look.Watermark?.Notice, "look.watermark.notice");
        Keys(look.Bumper?.Text, "look.bumper.text");
        Keys(look.Agenda.Heading, "look.agenda.heading");
        Keys(look.Agenda.WhatsNew, "look.agenda.whatsNew");
        Keys(look.Outro?.Text, "look.outro.text");
        Keys(look.Opening?.Card?.Text, "look.opening.card.text");
        Keys(look.Closing?.Card?.Text, "look.closing.card.text");
        Keys(config.Index.Title, "index.title");
        Keys(config.Index.Intro, "index.intro");

        foreach (var (extra, at) in config.Index.Extra.Select((e, i) => (e, i)))
            Keys(extra.Title, $"index.extra[{at}].title");

        return config with { Languages = [.. languages] };
    }

    /// <summary>Rewrites the language keys of <paramref name="map"/> in their canonical form.</summary>
    /// <param name="map">A map read from the file whose keys are languages; <c>null</c> when the key is not written.</param>
    /// <param name="key">Where the map is in <c>cueline.json</c>, for the message.</param>
    /// <param name="besides">A key that is not a language and stays as it is.</param>
    /// <exception cref="ProjectConfigException">A key that is not a language code, or two keys for one language.</exception>
    public static void Keys<T>(Dictionary<string, T>? map, string key, string? besides = null)
    {
        if (map is null)
            return;

        foreach (var written in map.Keys.ToList())
        {
            if (written == besides)
                continue;

            var canonical = Code(written, $"\"{key}\"", $"has the key '{written}'");

            if (canonical == written)
                continue;

            if (map.ContainsKey(canonical))
                throw new ProjectConfigException(
                    $"\"{key}\" in cueline.json names one language twice, as '{written}' and as '{canonical}'. Keep one of them.");

            map[canonical] = map[written];
            map.Remove(written);
        }
    }

    private static string Code(string? written, string key, string what)
        => LanguageCode.TryNormalize(written, out var canonical)
            ? canonical
            : throw new ProjectConfigException(
                $"{key} in cueline.json {what}, which is not a language code. Write it as \"en\", \"pl\" or \"en-GB\".");
}

using System.Diagnostics.CodeAnalysis;

namespace Cueline.Artifacts;

/// <summary>
/// The languages of a contract file as it is read, in their canonical form (<see cref="LanguageCode"/>):
/// a <c>steps.json</c> or <c>voice.json</c> left by a run before languages were canonical names
/// <c>en-gb</c>, and is read as <c>en-GB</c> so it still matches the project's languages. A file already
/// canonical comes back as it is, the same instance.
/// </summary>
internal static class DocumentLanguages
{
    /// <summary>The document as it was read, with its languages in canonical form; the same instance when they already are.</summary>
    public static T Of<T>(T document)
        => document switch
        {
            StepsDocument steps => (T)(object)Of(steps),
            VoiceDocument voice => (T)(object)Of(voice),
            _ => document,
        };

    private static StepsDocument Of(StepsDocument steps)
    {
        // A steps.json with no "steps" is written by someone else's writer; it is let through as it is, for
        // the reader that makes the film to refuse it by name (StepsReader), not as a NullReferenceException here.
        var lines = steps.Steps?.Select(s => s.Lines is null ? s : s with { Lines = Keys(s.Lines) }).ToList();
        var changed = !ReferenceEquals(List(steps.Languages), steps.Languages)
            || !ReferenceEquals(Keys(steps.Titles), steps.Titles)
            || !ReferenceEquals(Keys(steps.Descriptions), steps.Descriptions)
            || (lines?.Where((s, i) => !ReferenceEquals(s.Lines, steps.Steps![i].Lines)).Any() ?? false);

        return changed
            ? steps with { Languages = List(steps.Languages), Titles = Keys(steps.Titles), Descriptions = Keys(steps.Descriptions), Steps = lines! }
            : steps;
    }

    private static VoiceDocument Of(VoiceDocument voice)
        => ReferenceEquals(Keys(voice.Languages), voice.Languages) ? voice : voice with { Languages = Keys(voice.Languages) };

    /// <summary>The language in canonical form, or as written when it is not a language code.</summary>
    public static string One(string language)
        => LanguageCode.TryNormalize(language, out var canonical) ? canonical : language;

    /// <summary>Each language in canonical form, in the same order.</summary>
    public static IReadOnlyList<string> List(IReadOnlyList<string> languages)
        => languages is null || languages.All(l => One(l) == l) ? languages! : [.. languages.Select(One).Distinct(StringComparer.Ordinal)];

    /// <summary>The map with its language keys in canonical form, in the same order.</summary>
    [return: NotNullIfNotNull(nameof(map))]
    public static IReadOnlyDictionary<string, T>? Keys<T>(IReadOnlyDictionary<string, T>? map)
    {
        if (map is null || map.Keys.All(k => One(k) == k))
            return map;

        var canonical = new Dictionary<string, T>(StringComparer.Ordinal);

        foreach (var (language, value) in map)
            canonical.TryAdd(One(language), value);

        return canonical;
    }
}

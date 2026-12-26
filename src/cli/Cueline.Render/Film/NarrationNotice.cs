using Cueline.Artifacts;

namespace Cueline.Render;

/// <summary>
/// What a narrated film says about its narrator being synthesized, unless its creator turned that off
/// (<c>"markAiNarration"</c>): tags inside the file, for software, and one sentence in its description,
/// for people. It speaks of the narration only, never of the whole film.
/// </summary>
internal static class NarrationNotice
{
    /// <summary>The dedicated tag, kept under <c>keywords</c>: MP4 keeps only the keys it knows.</summary>
    public const string Keyword = "ai_generated=narration";

    private const string Opening = "AI-generated narration (";

    private const string Closing = "); " + Keyword;

    /// <summary>What the film's comment says about <paramref name="narrators"/>.</summary>
    public static string Comment(IReadOnlyList<VoiceNarrator> narrators)
        => $"{Opening}{Named(narrators, "voice")}{Closing}";

    /// <summary>The narrators a film's comment names, or none. What a film joined out of others carries over.</summary>
    public static IReadOnlyList<VoiceNarrator> Read(string comment)
    {
        var from = comment.IndexOf(Opening, StringComparison.Ordinal);
        var to = comment.IndexOf(Closing, StringComparison.Ordinal);

        if (from < 0 || to < from + Opening.Length)
            return [];

        return
        [
            .. comment[(from + Opening.Length)..to].Split("; ")
                .Select(n => n.Split(", voice ", 2))
                .Where(n => n.Length == 2)
                .Select(n => new VoiceNarrator(n[0], n[1])),
        ];
    }

    /// <summary>The description's sentence, in Polish for a Polish film and in English for any other.</summary>
    public static string Sentence(IReadOnlyList<VoiceNarrator> narrators, string language)
        => language.Split('-')[0].Equals("pl", StringComparison.OrdinalIgnoreCase)
            ? $"Lektor w tym filmie jest wygenerowany przez AI ({Named(narrators, "głos")})."
            : $"The narration in this film is AI-generated ({Named(narrators, "voice")}).";

    private static string Named(IReadOnlyList<VoiceNarrator> narrators, string voice)
        => string.Join("; ", narrators.Select(n => $"{n.Engine}, {voice} {Name(n.Voice)}").Distinct(StringComparer.Ordinal));

    /// <summary>A voice given as a model file is named without its folder, which is this machine's business.</summary>
    private static string Name(string voice)
    {
        var name = voice[(voice.LastIndexOfAny(['/', '\\']) + 1)..];

        return name.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase) ? name[..^5] : name;
    }
}

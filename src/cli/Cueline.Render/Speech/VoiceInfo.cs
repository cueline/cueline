using System.Text.RegularExpressions;

namespace Cueline.Render.Speech;

/// <summary>One voice an engine has.</summary>
/// <param name="Id">What goes in <c>"voice"</c> in <c>cueline.json</c>.</param>
/// <param name="Language">The language or languages it reads, as the engine writes them.</param>
/// <param name="Description">Anything else worth knowing when choosing: gender, quality, a name.</param>
internal sealed partial record VoiceInfo(string Id, string Language, string Description)
{
    /// <summary>A description made of the parts that are not blank, in order.</summary>
    public static string Describe(params string?[] parts)
        => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    /// <summary>Whether a voice's language matches what was asked for: <c>pl</c> matches <c>pl-PL</c> and <c>pl_PL</c>.</summary>
    public static bool SameLanguage(string? voiceLanguage, string? asked)
    {
        if (string.IsNullOrWhiteSpace(asked))
            return true;

        if (string.IsNullOrWhiteSpace(voiceLanguage))
            return false;

        var a = voiceLanguage.Replace('_', '-');
        var b = asked.Trim().Replace('_', '-');

        return a.Equals(b, StringComparison.OrdinalIgnoreCase)
            || a.StartsWith(b + "-", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The language a voice is in, from the start of its name — <c>en-US-AvaNeural</c> and
    /// <c>pl-PL-Wavenet-A</c> are <c>en-US</c> and <c>pl-PL</c> — or <paramref name="fallback"/>.
    /// </summary>
    public static string LocaleOf(string voice, string fallback)
    {
        var match = LocalePattern().Match(voice);

        return match.Success ? match.Groups[1].Value : fallback;
    }

    [GeneratedRegex(@"^([a-z]{2,3}-[A-Z]{2,4})-", RegexOptions.CultureInvariant)]
    private static partial Regex LocalePattern();
}

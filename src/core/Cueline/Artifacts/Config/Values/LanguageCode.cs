using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Cueline.Artifacts;

/// <summary>
/// A language code as BCP 47 writes it: the one rule for every place Cueline takes a language (the
/// init wizard, the MCP tools, stories and the lexicon). Any case is taken, and <c>_</c> joins subtags
/// like <c>-</c>; the canonical form is what is stored and compared: <c>en</c>, <c>pt-BR</c>,
/// <c>zh-Hant-TW</c>, <c>es-419</c>.
/// </summary>
internal static class LanguageCode
{
    private const int LanguageMinLength = 2;
    private const int LanguageMaxLength = 3;
    private const int SubtagMaxLength = 8;
    private const int RegionLength = 2;
    private const int ScriptLength = 4;
    private const int SingletonLength = 1;

    private static readonly char[] Separators = ['-', '_'];

    /// <summary>Whether <paramref name="code"/> is a language code in any spelling: <c>en</c>, <c>PT_br</c>, <c>sr-latn-rs</c>.</summary>
    public static bool IsValid([NotNullWhen(true)] string? code) => TryNormalize(code, out _);

    /// <summary>The canonical form of <paramref name="code"/>; throws when it is not a language code.</summary>
    /// <exception cref="ArgumentException"><paramref name="code"/> is not a language code.</exception>
    public static string Normalize(string code)
        => TryNormalize(code, out var canonical)
            ? canonical
            : throw new ArgumentException($"'{code}' is not a language code.", nameof(code));

    /// <summary>
    /// A language tag as a story writes it, trimmed and in its canonical BCP 47 form — or, when it is no
    /// language code, trimmed and lower-cased.
    /// <para>
    /// Tags end up as directory names: <c>en</c> and <c>EN</c>, or <c>pt_br</c> and <c>pt-BR</c>, must not
    /// become two films. A typo is kept, lower-cased, so the story stops where it is checked against the
    /// project's languages, with the step that wrote it.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="language"/> is empty.</exception>
    public static string NormalizeOrLower(string language)
    {
        if (string.IsNullOrWhiteSpace(language))
            throw new ArgumentException("A language tag cannot be empty.", nameof(language));

        var trimmed = language.Trim();

        return TryNormalize(trimmed, out var canonical) ? canonical : trimmed.ToLowerInvariant();
    }

    /// <summary>
    /// The canonical form of <paramref name="code"/>: the language in lower case, a two-letter region in
    /// upper case, a four-letter script in title case, everything else in lower case (and everything
    /// after a one-character subtag such as <c>x</c>), joined by <c>-</c>.
    /// </summary>
    /// <returns>Whether <paramref name="code"/> is a language code: two or three letters, then subtags of one to eight letters or digits.</returns>
    public static bool TryNormalize([NotNullWhen(true)] string? code, [NotNullWhen(true)] out string? canonical)
    {
        canonical = null;

        if (string.IsNullOrEmpty(code))
            return false;

        var subtags = code.Split(Separators);

        if (subtags[0].Length is < LanguageMinLength or > LanguageMaxLength || !subtags[0].All(char.IsAsciiLetter))
            return false;

        var written = new StringBuilder(code.Length);
        var extension = false;

        foreach (var (subtag, index) in subtags.Select((s, i) => (s, i)))
        {
            if (subtag.Length is 0 or > SubtagMaxLength || !subtag.All(char.IsAsciiLetterOrDigit))
                return false;

            if (index > 0)
                written.Append('-');

            extension |= index > 0 && subtag.Length == SingletonLength;

            written.Append(Cased(subtag, index == 0 || extension));
        }

        canonical = written.ToString();

        return true;
    }

    private static string Cased(string subtag, bool lower)
    {
        if (lower || !subtag.All(char.IsAsciiLetter))
            return subtag.ToLowerInvariant();

        return subtag.Length switch
        {
            RegionLength => subtag.ToUpperInvariant(),
            ScriptLength => string.Concat(subtag[..1].ToUpperInvariant(), subtag[1..].ToLowerInvariant()),
            _ => subtag.ToLowerInvariant(),
        };
    }
}

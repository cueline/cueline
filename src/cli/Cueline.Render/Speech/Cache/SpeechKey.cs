using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Cueline.Render.Speech;

/// <summary>
/// What makes one spoken clip the same as another.
/// <para>
/// This is the whole of the cost saving. A project with a dozen films in two languages holds several
/// hundred sentences, and almost none of them change when one of them does. Asked properly, a paid
/// service is called once per sentence, ever — across every machine that shares the cache.
/// </para>
/// </summary>
internal static partial class SpeechKey
{
    /// <summary>
    /// The key for one paragraph: what is said, who says it, and in what language.
    /// <para>
    /// <b>The text must already be expanded.</b> Keying on what a story wrote rather than on what
    /// the narrator receives would leave every clip looking current after a pronunciation is fixed,
    /// and the next film would ship the old, mispronounced audio without a word of warning.
    /// </para>
    /// </summary>
    public static string For(string expandedText, string engine, string voice, string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expandedText);

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(expandedText))))
            .ToLowerInvariant();

        return $"{hash}-{Safe(engine)}-{Safe(voice)}-{Safe(language)}";
    }

    /// <summary>
    /// Whitespace is flattened before hashing, so rewrapping a long sentence in the editor does not
    /// throw away a clip that sounds exactly the same. Anything that changes the words changes the
    /// key, which is what it is for.
    /// </summary>
    internal static string Normalize(string text) => Whitespace().Replace(text.Trim(), " ");

    /// <summary>The longest part kept as it is written; a longer one is shortened to a stable hash.</summary>
    internal const int LongestPart = 80;

    /// <summary>
    /// Names of engines, voices and languages end up in file names. Voice identifiers in particular
    /// are whatever a provider felt like — slashes and colons included.
    /// <para>
    /// A voice can also carry a whole style description (OpenAI instructions, an Azure style), and a
    /// file name made of it passes the path limit. A part longer than <see cref="LongestPart"/> keeps
    /// its beginning for whoever reads the folder and ends in a hash of the whole of it. Shorter parts
    /// stay exactly as they always were: the clips already paid for are found under those names.
    /// </para>
    /// </summary>
    private static string Safe(string part)
    {
        var trimmed = part.Trim().ToLowerInvariant();
        var safe = Unsafe().Replace(trimmed, "_");

        if (safe.Length <= LongestPart)
            return safe;

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(trimmed)))[..32].ToLowerInvariant();

        return $"{safe[..(LongestPart - hash.Length - 1)]}_{hash}";
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"[^a-z0-9._-]")]
    private static partial Regex Unsafe();
}

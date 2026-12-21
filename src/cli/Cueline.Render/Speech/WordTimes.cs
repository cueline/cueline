using System.Globalization;
using System.Text;

using Cueline.Artifacts;

namespace Cueline.Render.Speech;

/// <summary>
/// When each word of a clip is said: worked out from the length of the words when the engine could
/// not tell, and moved from the words the narrator said onto the words the viewer reads.
/// <para>
/// The two lists differ. The narrator says <c>Zorbiku</c> where the subtitles show <c>Zorbicu</c>,
/// says a date in four words that the screen writes in one, and a service may count a full stop as a
/// word of its own. <see cref="Align"/> matches the words that are the same in both and spreads the
/// rest over the time between them, so a marked word and a word-by-word subtitle land on the word the
/// viewer sees.
/// </para>
/// </summary>
internal static class WordTimes
{
    /// <summary>
    /// When each word of <paramref name="text"/> is said in a clip of <paramref name="ms"/>, guessed
    /// from how long each word is to say: its syllables, and a breath after a comma or a full stop.
    /// What an engine that cannot tell (Piper, a program) gets, marked as estimated wherever it is written.
    /// </summary>
    public static IReadOnlyList<VoiceWord> Estimate(string text, int ms)
    {
        ArgumentNullException.ThrowIfNull(text);

        var words = Split(text);

        if (words.Length == 0)
            return [];

        // A voice starts and ends with a little silence of its own.
        var lead = Math.Min(100, Math.Max(0, ms) / 20);

        return Spread(words, lead, Math.Max(lead, ms - lead));
    }

    /// <summary>
    /// The words of <paramref name="written"/> — the text as the viewer reads it — with the times of
    /// <paramref name="spoken"/>, the words the narrator said. Where the two have as many words, word
    /// for word; otherwise the words that read the same in both keep their times and the others share
    /// the time between them by their length. Without spoken words, an <see cref="Estimate"/>.
    /// </summary>
    /// <param name="written">The paragraph as the viewer reads it.</param>
    /// <param name="spoken">When the narrator said each word, from the start of the clip.</param>
    /// <param name="ms">How long the clip lasts.</param>
    public static IReadOnlyList<VoiceWord> Align(string written, IReadOnlyList<VoiceWord>? spoken, int ms)
    {
        ArgumentNullException.ThrowIfNull(written);

        var words = Split(written);

        if (words.Length == 0)
            return [];

        var times = Normalize(spoken ?? [], ms);

        if (times.Count == 0)
            return Estimate(written, ms);

        if (times.Count == words.Length)
            return [.. words.Select((w, i) => new VoiceWord(w, times[i].StartMs, times[i].EndMs))];

        return Fill(words, times, Matched(words, times));
    }

    /// <summary>
    /// For each written word, the spoken word that reads the same, matched in order, never more than
    /// eight words apart: a date or a number said in several words is still caught up with.
    /// </summary>
    private static int?[] Matched(string[] words, IReadOnlyList<VoiceWord> times)
    {
        var matched = new int?[words.Length];
        var next = 0;

        for (var i = 0; i < words.Length && next < times.Count; i++)
        {
            var key = Key(words[i]);

            if (key.Length == 0)
                continue;

            for (var k = next; k < Math.Min(times.Count, next + 8); k++)
            {
                if (Key(times[k].Word) == key)
                {
                    matched[i] = k;
                    next = k + 1;
                    break;
                }
            }
        }

        return matched;
    }

    /// <summary>
    /// Every written word with a time: a matched word its spoken word's, and a run of words with no
    /// match the time between the matched word before it and the one after it, shared by length.
    /// </summary>
    private static VoiceWord[] Fill(string[] words, IReadOnlyList<VoiceWord> times, int?[] matched)
    {
        var aligned = new VoiceWord[words.Length];
        var at = 0;

        while (at < words.Length)
        {
            if (matched[at] is { } k)
            {
                aligned[at] = new VoiceWord(words[at], times[k].StartMs, times[k].EndMs);
                at++;
                continue;
            }

            var end = at;

            while (end < words.Length && matched[end] is null)
                end++;

            var from = at == 0 ? times[0].StartMs : aligned[at - 1].EndMs;
            var to = end < words.Length ? times[matched[end]!.Value].StartMs : times[^1].EndMs;

            var spread = Spread(words[at..end], from, Math.Max(from, to));

            for (var i = 0; i < spread.Count; i++)
                aligned[at + i] = spread[i];

            at = end;
        }

        return aligned;
    }

    /// <summary>
    /// The times an engine gave, made safe to use: in order, inside the clip, each ending no later
    /// than the next begins and no earlier than it began. A service that gives only when a word starts
    /// (Google's marks) has each word end where the next one starts, and the last where the clip does.
    /// </summary>
    public static IReadOnlyList<VoiceWord> Normalize(IReadOnlyList<VoiceWord> words, int ms)
    {
        ArgumentNullException.ThrowIfNull(words);

        var sorted = words
            .Where(w => !string.IsNullOrWhiteSpace(w.Word))
            .OrderBy(w => w.StartMs)
            .ToList();

        var length = Math.Max(0, ms);
        var normal = new List<VoiceWord>(sorted.Count);

        for (var i = 0; i < sorted.Count; i++)
        {
            var start = Math.Clamp(sorted[i].StartMs, 0, length);
            var limit = i + 1 < sorted.Count ? Math.Clamp(sorted[i + 1].StartMs, start, length) : length;
            var end = sorted[i].EndMs > start ? Math.Min(sorted[i].EndMs, limit) : limit;

            normal.Add(new VoiceWord(sorted[i].Word, start, Math.Max(start, end)));
        }

        return normal;
    }

    /// <summary>The words of a text, split at whitespace.</summary>
    internal static string[] Split(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// How long a word is to say, in syllables (groups of vowels; a number by its digits), and how long
    /// the breath after it is, in the same units.
    /// </summary>
    internal static (double Word, double Breath) Weight(string word)
    {
        var syllables = 0;
        var digits = 0;
        var inVowel = false;

        foreach (var c in word.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsDigit(c))
            {
                digits++;
                inVowel = false;
                continue;
            }

            var vowel = Vowels.Contains(char.ToLowerInvariant(c), StringComparison.Ordinal);

            if (vowel && !inVowel)
                syllables++;

            inVowel = vowel;
        }

        var last = word.TrimEnd('"', '\'', ')', '”', '’', '»').LastOrDefault();
        var breath = last switch
        {
            '.' or '!' or '?' or '…' => 1.0,
            ',' or ';' or ':' or '—' => 0.5,
            _ => 0.0,
        };

        return (Math.Max(1, syllables + digits), breath);
    }

    /// <summary>Words spread over a span of time by their weight, the breath after the last one left out.</summary>
    private static List<VoiceWord> Spread(string[] words, int from, int to)
    {
        var weights = words.Select(Weight).ToList();
        var total = weights.Sum(w => w.Word) + weights.Take(weights.Count - 1).Sum(w => w.Breath);
        var unit = total > 0 ? (to - from) / total : 0;
        var spread = new List<VoiceWord>(words.Length);
        var at = (double)from;

        for (var i = 0; i < words.Length; i++)
        {
            var start = at;
            var end = start + (weights[i].Word * unit);

            spread.Add(new VoiceWord(words[i], (int)Math.Round(start), (int)Math.Round(Math.Min(end, to))));

            at = end + (i < words.Length - 1 ? weights[i].Breath * unit : 0);
        }

        return spread;
    }

    /// <summary>A word as it is compared: its letters and digits, in lower case, without accents.</summary>
    private static string Key(string word)
    {
        var key = new StringBuilder(word.Length);

        foreach (var c in word.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
                key.Append(char.ToLowerInvariant(c));
        }

        return key.ToString();
    }

    // The vowels of the Latin and Cyrillic alphabets, accents taken off before looking; y is a vowel
    // in Polish and Czech, and near enough to one in English.
    private const string Vowels = "aeiouyæøœаеёиоуыэюяіїє";
}

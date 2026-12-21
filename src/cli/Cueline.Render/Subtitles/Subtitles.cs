using System.Text;

namespace Cueline.Render;

/// <summary>
/// Writes the subtitles, from the same words the narrator read.
/// <para>
/// Free, in the sense that the work was already done: the text exists, and the plan already knows
/// when each paragraph is spoken. What it buys is not small — a film nobody can hear is a film
/// nobody can use, and a transcript is the only part of a video a search engine can read.
/// </para>
/// <para>
/// Written as a file beside the film rather than burned into the picture. Burned-in subtitles
/// cannot be turned off, cannot be translated, and cover the very screen the viewer is being asked
/// to look at. The one exception is the vertical and square versions, made for feeds that play
/// without sound and show no subtitle file — see <see cref="BurnedSubtitles"/>.
/// </para>
/// </summary>
internal static class Subtitles
{
    /// <summary>Writes a WebVTT file and returns where it landed.</summary>
    public static string Write(FilmPlan plan, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return TextFile.Write(outputPath, ToText(plan));
    }

    /// <summary>Renders the subtitles without touching the disk.</summary>
    public static string ToText(FilmPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var text = new StringBuilder("WEBVTT\n");
        var clips = plan.Clips.Where(c => !string.IsNullOrWhiteSpace(c.Text)).ToList();

        // Word by word: the words not yet said are greyed — the style a browser reads from a STYLE
        // block before the first cue, and a player that reads none ignores.
        if (clips.Any(c => c.Words is { Count: > 0 }))
            text.Append('\n').Append("STYLE\n").Append(FutureStyle).Append('\n');

        foreach (var clip in clips)
        {
            text.Append('\n')
                .Append(CueTimes.Vtt(clip.AtMs)).Append(" --> ").Append(CueTimes.Vtt(clip.AtMs + clip.Ms)).Append('\n')
                .Append(clip.Words is { Count: > 0 } words ? WordByWord(clip, words) : clip.Text).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>How a word not yet said looks in a browser: grey, the said ones in the player's own colour.</summary>
    internal const string FutureStyle = "::cue(:future) { color: #9e9e9e; }";

    /// <summary>
    /// A subtitle with a WebVTT timestamp before every word but the first — <c>Click &lt;00:00:01.350&gt;Save</c> —
    /// the moment the narrator says it. Each lies inside the cue and after the one before it, as the
    /// WebVTT standard asks; the text is escaped, since a tag is now something the line can hold.
    /// </summary>
    private static string WordByWord(PlacedClip clip, IReadOnlyList<Cueline.Artifacts.VoiceWord> words)
    {
        var line = new StringBuilder();
        var end = clip.AtMs + clip.Ms;
        var last = clip.AtMs;

        for (var i = 0; i < words.Count; i++)
        {
            if (i > 0)
            {
                line.Append(' ');

                var at = Math.Max(last + 1, clip.AtMs + words[i].StartMs);

                if (at < end)
                {
                    line.Append('<').Append(CueTimes.Vtt(at)).Append('>');
                    last = at;
                }
            }

            line.Append(Escape(words[i].Word));
        }

        return line.ToString();
    }

    /// <summary>The characters WebVTT reads as markup, written as text.</summary>
    private static string Escape(string text)
        => text.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);

    /// <summary>
    /// Writes the same words as SubRip, beside the WebVTT file, and returns where it landed.
    /// <para>
    /// SubRip because it is what LinkedIn takes — it refuses WebVTT — and what most editors and
    /// players read. Always written, beside every film: it costs nothing the WebVTT did not, and
    /// a film posted to a feed with no subtitles is a film nobody hears.
    /// </para>
    /// </summary>
    public static string WriteSrt(FilmPlan plan, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return TextFile.Write(outputPath, ToSrt(plan));
    }

    /// <summary>The longest line of a SubRip subtitle — the broadcast rule, and what a phone shows comfortably.</summary>
    public const int SrtLineChars = 42;

    /// <summary>
    /// Renders the SubRip subtitles without touching the disk.
    /// <para>
    /// Cut into pieces of at most two lines, not one subtitle per paragraph as in the WebVTT file. A
    /// feed's player shows a subtitle over the picture at the size it likes, and a whole paragraph
    /// there covers half the screen; the WebVTT file stays as it was, for everything already reading it.
    /// </para>
    /// </summary>
    public static string ToSrt(FilmPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var text = new StringBuilder();
        var n = 0;

        foreach (var piece in Pieces(plan, SrtLineChars))
        {
            if (n > 0)
                text.Append('\n');

            text.Append(++n).Append('\n')
                .Append(CueTimes.Srt(piece.AtMs)).Append(" --> ").Append(CueTimes.Srt(piece.EndMs)).Append('\n')
                .Append(TwoLines(piece.Text, SrtLineChars)).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// Every paragraph cut into pieces short enough to read at a glance: at most two lines of
    /// <paramref name="lineChars"/>, broken after a sentence where one ends near enough, and each
    /// given a share of the paragraph's time as large as its share of the words.
    /// </summary>
    public static List<SubtitlePiece> Pieces(FilmPlan plan, int lineChars)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var pieces = new List<SubtitlePiece>();
        var budget = Math.Max(8, lineChars * 2);

        foreach (var clip in plan.Clips.Where(c => !string.IsNullOrWhiteSpace(c.Text)))
        {
            var chunks = Chunk(clip.Text, budget);
            var total = chunks.Sum(c => c.Length);
            var before = 0;
            var word = 0;

            // Word by word, each piece carries its own words with their moments in the film. The
            // piece is still shown for its share of the paragraph, as without them.
            var timed = clip.Words is { } words && words.Count == Words(clip.Text).Length ? words : null;

            foreach (var chunk in chunks)
            {
                var from = clip.AtMs + (int)((long)clip.Ms * before / total);

                before += chunk.Length;

                var count = Words(chunk).Length;
                var said = timed is null
                    ? null
                    : timed.Skip(word).Take(count).Select(w => w with { StartMs = clip.AtMs + w.StartMs, EndMs = clip.AtMs + w.EndMs }).ToList();

                word += count;

                pieces.Add(new SubtitlePiece(from, clip.AtMs + (int)((long)clip.Ms * before / total), chunk) { Words = said });
            }
        }

        return pieces;
    }

    private static List<string> Chunk(string text, int budget)
    {
        var chunks = new List<string>();
        var current = new StringBuilder();
        var overflowed = false;

        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > budget)
            {
                chunks.Add(current.ToString());
                current.Clear();
                overflowed = true;
            }

            if (current.Length > 0)
                current.Append(' ');

            current.Append(word);

            // A sentence that has ended closes the piece, once the piece is long enough to be worth one:
            // a subtitle that runs on into the next sentence for two words reads as one thought.
            if (current.Length >= budget * 0.4 && EndsSentence(word))
            {
                chunks.Add(current.ToString());
                current.Clear();
                overflowed = false;
            }
        }

        // A few words left over at the end — cut off from their sentence because it ran too long —
        // would flash up on their own for a tenth of a second, too briefly to read. They share the
        // last piece's words instead: the two split evenly. Not after a sentence that ended: a short
        // sentence of its own is a thought of its own.
        if (current.Length > 0 && chunks.Count > 0 && overflowed && current.Length < budget * 0.3)
        {
            var both = $"{chunks[^1]} {current}";
            var at = NearestSpace(both, both.Length / 2);

            chunks[^1] = both[..at];
            chunks.Add(both[(at + 1)..]);
        }
        else if (current.Length > 0)
        {
            chunks.Add(current.ToString());
        }

        return chunks;
    }

    private static string[] Words(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Whether a word ends a sentence, closing quotes and brackets aside.</summary>
    private static bool EndsSentence(string word)
    {
        var bare = word.TrimEnd('"', '\'', ')', '”', '’', '»');

        return bare.Length > 0 && bare[^1] is '.' or '!' or '?' or '…' or ':' or ';';
    }

    /// <summary>
    /// A piece longer than one line, broken in two at the space nearest its middle among those that
    /// leave both lines within <paramref name="lineChars"/> — or nearest the middle at all, when no
    /// space does (a word too long for a line), and as it is when it has no space.
    /// </summary>
    internal static string TwoLines(string text, int lineChars, string newline = "\n")
    {
        if (text.Length <= lineChars)
            return text;

        var middle = text.Length / 2;
        var best = -1;
        var fits = false;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != ' ')
                continue;

            var both = i <= lineChars && text.Length - i - 1 <= lineChars;

            if (best < 0 || (both && !fits) || (both == fits && Math.Abs(i - middle) < Math.Abs(best - middle)))
            {
                best = i;
                fits = both;
            }
        }

        return best < 0 ? text : $"{text[..best]}{newline}{text[(best + 1)..]}";
    }

    /// <summary>The space in a text nearest a position.</summary>
    private static int NearestSpace(string text, int position)
    {
        var best = -1;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ' && (best < 0 || Math.Abs(i - position) < Math.Abs(best - position)))
                best = i;
        }

        return best;
    }
}

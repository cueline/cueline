using System.Text;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// The subtitles burned into a vertical or square version, as an ASS script for libass.
/// <para>
/// Burned in there, unlike in the film, because a feed plays without sound and shows no subtitle file:
/// whoever scrolls past reads the picture or gets nothing. ASS rather than SubRip because its look can
/// be set exactly — large white type on a dark box, a safe distance above whatever the platform lays
/// over the bottom of the video — in the version's own pixels, the same on every machine.
/// </para>
/// </summary>
internal static class BurnedSubtitles
{
    /// <summary>
    /// The script for one version: the narration cut into pieces of at most two lines of
    /// <see cref="SocialFormat.LineChars"/>, each shown while it is said.
    /// </summary>
    public static string Script(FilmPlan plan, SocialFormat format)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(format);

        var pieces = Subtitles.Pieces(plan, format.LineChars);

        // Word by word, a word not yet said is grey (SecondaryColour) and fills white as it is said.
        var karaoke = pieces.Any(p => p.Words is { Count: > 0 });
        var side = (int)Math.Round(format.Width * 0.07);
        var bottom = (int)Math.Round(format.Height * format.BottomMarginShare);
        var box = Math.Max(8, format.FontSize / 5);

        var script = new StringBuilder()
            .Append("[Script Info]\n")
            .Append("ScriptType: v4.00+\n")
            .Append("PlayResX: ").Append(Number(format.Width)).Append('\n')
            .Append("PlayResY: ").Append(Number(format.Height)).Append('\n')

            // Each piece is broken into two balanced lines here, before libass sees it: two lines of
            // nearly equal length read faster than one long and one short. libass still wraps, with
            // the same balance, a line that comes out wider than the picture anyway.
            .Append("WrapStyle: 0\n")
            .Append("ScaledBorderAndShadow: yes\n")
            .Append('\n')
            .Append("[V4+ Styles]\n")
            .Append("Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, ")
            .Append("Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, ")
            .Append("Alignment, MarginL, MarginR, MarginV, Encoding\n")

            // White, bold, on a box of black at three quarters (BorderStyle 3: the "outline" is a box,
            // in OutlineColour). Arial by name: fontconfig gives the nearest sans-serif where it is
            // missing — Liberation Sans or DejaVu Sans on Linux.
            .Append("Style: Default,Arial,").Append(Number(format.FontSize))
            .Append(karaoke ? ",&H00FFFFFF,&H009E9E9E,&H40000000,&H00000000,-1,0,0,0,100,100,0,0,3," : ",&H00FFFFFF,&H00FFFFFF,&H40000000,&H00000000,-1,0,0,0,100,100,0,0,3,")
            .Append(Number(box)).Append(",0,2,")
            .Append(Number(side)).Append(',').Append(Number(side)).Append(',').Append(Number(bottom)).Append(",1\n")
            .Append('\n')
            .Append("[Events]\n")
            .Append("Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n");

        var shownUntil = 0;

        for (var p = 0; p < pieces.Count; p++)
        {
            var piece = pieces[p];
            var (from, to) = (piece.AtMs, piece.EndMs);

            // Word by word, a piece is up while its own words are said: from its first word, or earlier
            // when its share of the paragraph begins earlier, to its last — and never over its
            // neighbours. A piece timed by its share of the letters alone would fill its words late or
            // drop its last ones when the narrator's pace is uneven.
            if (piece.Words is { Count: > 0 } said)
            {
                from = Math.Max(shownUntil, Math.Min(from, said[0].StartMs));
                to = Math.Max(to, said[^1].EndMs);

                if (p + 1 < pieces.Count && pieces[p + 1].Words is { Count: > 0 } next)
                    to = Math.Min(to, Math.Max(said[^1].EndMs, next[0].StartMs));

                to = Math.Max(to, from + 10);
            }

            shownUntil = to;

            script.Append("Dialogue: 0,").Append(CueTimes.Ass(from)).Append(',').Append(CueTimes.Ass(to))
                .Append(",Default,,0,0,0,,")
                .Append(piece.Words is { Count: > 0 } words
                    ? Karaoke(from, words, format.LineChars)
                    : Subtitles.TwoLines(Escape(piece.Text), format.LineChars, @"\N"))
                .Append('\n');
        }

        return script.ToString();
    }

    /// <summary>
    /// A piece filled in word by word, in centiseconds from <paramref name="from"/>: <c>{\k…}</c> for
    /// a silence (before the first word, between two words) and <c>{\kf…}</c> for each word for as
    /// long as it is said. Broken into two lines where the piece without the tags would be, so the
    /// tags change nothing about where a line ends.
    /// </summary>
    internal static string Karaoke(int from, IReadOnlyList<Cueline.Artifacts.VoiceWord> words, int lineChars)
    {
        var plain = words.Select(w => Escape(w.Word)).ToList();
        var lines = Subtitles.TwoLines(string.Join(' ', plain), lineChars).Split('\n');
        var firstLine = lines.Length > 1 ? lines[0].Split(' ').Length : int.MaxValue;
        var text = new StringBuilder();
        var at = from;

        for (var i = 0; i < words.Count; i++)
        {
            if (i > 0)
                text.Append(i == firstLine ? @"\N" : " ");

            var silence = Centiseconds(words[i].StartMs - at);

            if (silence > 0)
            {
                text.Append(@"{\k").Append(Number(silence)).Append('}');
                at += silence * 10;
            }

            var length = Math.Max(1, Centiseconds(words[i].EndMs - at));

            text.Append(@"{\kf").Append(Number(length)).Append('}').Append(plain[i]);
            at += length * 10;
        }

        return text.ToString();
    }

    private static int Centiseconds(int ms) => Math.Max(0, (int)Math.Round(ms / 10.0));

    /// <summary>
    /// The text as ASS shows it literally. A brace opens an override block and a backslash a code, so
    /// a sentence that happens to contain either would be read as instructions, not words. A backslash
    /// becomes a slash — every font has one, and a path reads the same either way.
    /// </summary>
    internal static string Escape(string text)
        => text
            .Replace('{', '(')
            .Replace('}', ')')
            .Replace('\\', '/')
            .Replace('\r', ' ')
            .Replace('\n', ' ');
}

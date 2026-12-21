using System.Globalization;
using System.Text;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// When the music goes down and how loud it is at every moment, worked out from the plan.
/// <para>
/// <b>From the plan, not from listening.</b> ffmpeg can duck one track under another by ear
/// (<c>sidechaincompress</c>), but by ear means a threshold, an attack and a release: a quiet word
/// slips under it, a breath sets it off, and the same film ducks a little differently on another
/// build. Here the moment every sentence starts and ends is already known — it is what the plan is
/// for — so the music's loudness is written down as a function of time before ffmpeg starts. The same
/// plan gives the same film, every time.
/// </para>
/// </summary>
internal static class Music
{
    /// <summary>
    /// The shortest stretch of quiet between sentences the music comes back for, beyond its two fades.
    /// A breath between two paragraphs is a few hundred milliseconds; music swelling into each of them
    /// pumps, and is worse than music that stays down.
    /// </summary>
    public const int ShortestReturnMs = 1000;

    /// <summary>How long the music takes to fade away at the end of the film.</summary>
    public const int EndFadeMs = 2000;

    /// <summary>
    /// The stretches the music is down for: every sentence, joined to the next where the quiet between
    /// them is too short for the music to come back in — shorter than two fades and
    /// <see cref="ShortestReturnMs"/>.
    /// </summary>
    public static IReadOnlyList<(int FromMs, int ToMs)> Ducks(IEnumerable<PlacedClip> clips, int fadeMs)
    {
        ArgumentNullException.ThrowIfNull(clips);

        var ducks = new List<(int FromMs, int ToMs)>();
        var join = (2 * Math.Max(0, fadeMs)) + ShortestReturnMs;

        foreach (var clip in clips.Where(c => c.Ms > 0).OrderBy(c => c.AtMs))
        {
            var (from, to) = (clip.AtMs, clip.AtMs + clip.Ms);

            if (ducks.Count > 0 && from - ducks[^1].ToMs < join)
                ducks[^1] = (ducks[^1].FromMs, Math.Max(ducks[^1].ToMs, to));
            else
                ducks.Add((from, to));
        }

        return ducks;
    }

    /// <summary>
    /// The music's loudness as an expression of time <c>t</c>, for ffmpeg's <c>volume</c> filter.
    /// <para>
    /// The track's level less, for every stretch it ducks under, a trapezium: rising over
    /// <paramref name="fadeMs"/> before the first word, flat while the narrator speaks, falling over the
    /// same after the last. The stretches are at least two fades apart (see <see cref="Ducks"/>), so no
    /// two trapezia overlap and the sum never ducks below <paramref name="duckTo"/>.
    /// </para>
    /// </summary>
    public static string Volume(IReadOnlyList<(int FromMs, int ToMs)> ducks, double volume, double duckTo, int fadeMs)
    {
        ArgumentNullException.ThrowIfNull(ducks);

        var level = Level(volume);

        if (ducks.Count == 0 || volume <= duckTo)
            return level;

        var terms = new StringBuilder();

        foreach (var (from, to) in ducks)
        {
            if (terms.Length > 0)
                terms.Append('+');

            if (fadeMs <= 0)
            {
                terms.Append("between(t,").Append(Seconds(from)).Append(',').Append(Seconds(to)).Append(')');
                continue;
            }

            var fade = Seconds(fadeMs);

            // A sentence in the first moments of the film starts its fade before zero; in brackets,
            // so the expression reads t-(-0.2) rather than t--0.2.
            var start = from - fadeMs < 0 ? $"({Seconds(from - fadeMs)})" : Seconds(from - fadeMs);

            terms.Append("clip((t-").Append(start).Append(")/").Append(fade).Append(",0,1)")
                .Append("*clip((").Append(Seconds(to + fadeMs)).Append("-t)/").Append(fade).Append(",0,1)");
        }

        return $"{level}-{Level(volume - duckTo)}*({terms})";
    }

    /// <summary>
    /// The music's whole chain in the filter graph, from its input to <c>[music]</c>: one channel at
    /// the narration's rate, cut to the film's length, ducked, faded in at the start and away at the end.
    /// </summary>
    /// <param name="input">The music's input number.</param>
    /// <param name="music">What the project asked for.</param>
    /// <param name="ducks">When the narrator speaks; see <see cref="Ducks"/>.</param>
    /// <param name="durationMs">How long the film is.</param>
    public static string Chain(int input, MusicOptions music, IReadOnlyList<(int FromMs, int ToMs)> ducks, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(music);

        var fadeIn = Math.Min(Math.Max(0, music.FadeMs), durationMs / 4);
        var fadeOut = Math.Min(EndFadeMs, durationMs / 4);
        var chain = new StringBuilder()
            .Append('[').Append(input.ToString(CultureInfo.InvariantCulture)).Append(":a]")
            .Append(CultureInfo.InvariantCulture, $"aresample={Cutter.SampleRate},aformat=channel_layouts=mono,")
            .Append("atrim=duration=").Append(Seconds(durationMs)).Append(",asetpts=PTS-STARTPTS,")

            // The loudness is worked out once per frame of sound; frames of 10 ms make a fade a hundred
            // small steps a second rather than a staircase of the decoder's own frame size.
            .Append("asetnsamples=n=480,")
            .Append("volume=eval=frame:volume='").Append(Volume(ducks, music.Volume, music.DuckTo, music.FadeMs)).Append('\'');

        if (fadeIn > 0)
            chain.Append(",afade=t=in:st=0:d=").Append(Seconds(fadeIn));

        if (fadeOut > 0)
            chain.Append(",afade=t=out:st=").Append(Seconds(durationMs - fadeOut)).Append(":d=").Append(Seconds(fadeOut));

        return chain.Append("[music]").ToString();
    }

    /// <summary>A volume, with the four decimals a quiet duck needs.</summary>
    private static string Level(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}

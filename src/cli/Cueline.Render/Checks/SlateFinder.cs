namespace Cueline.Render;

/// <summary>
/// Finds the clapperboard in a recording: the moment the card stopped filling the screen.
/// <para>
/// That moment and the reading the recorder wrote down when it took the card away are the same
/// instant, and the difference between them is how far the run's clock runs ahead of this file.
/// It is the only honest way to get that number — see <see cref="SlateCard"/> for why the obvious
/// arithmetic on file lengths gives a wrong one.
/// </para>
/// </summary>
internal sealed class SlateFinder(string command = FfmpegCommands.Ffmpeg)
{
    /// <summary>
    /// How often the head of the recording is sampled: every ten milliseconds.
    /// <para>
    /// Not the recorder's own rate. Playwright records at twenty-five, but a desktop take is
    /// captured by gdigrab at thirty with frames dropped whenever the machine is busy, and resampling
    /// that to twenty-five places the card's end anywhere within a forty millisecond window. Sampled this finely the picture is read at what are, to within ten
    /// milliseconds, its own timestamps, whatever rate it was recorded at. Three bytes a sample —
    /// the twenty seconds read here are six kilobytes.
    /// </para>
    /// <para>
    /// Rounded up (<c>round=up</c>), so a frame is never seen before it was really on screen: the
    /// end of the card can come out a few milliseconds late, which moves the film away from the
    /// card, but never early, which would move it into it.
    /// </para>
    /// </summary>
    internal const int SamplesPerSecond = 100;

    /// <summary>
    /// How much of the head to look through. The card is held for four seconds and the recorder
    /// starts within about three, so anything beyond this is a card that was never filmed —
    /// and a colour matched this late would be a false one.
    /// </summary>
    private const int LookMs = 20_000;

    /// <summary>
    /// How far each channel may be from the card's colour and still count.
    /// <para>
    /// Not zero: the picture is scaled to a single pixel and the whole thing goes through a video
    /// encoder on the way, so an exactly uniform magenta arrives as very nearly one. Not generous
    /// either — this has to fail to match an interface rather than match one loosely.
    /// </para>
    /// </summary>
    private const int Tolerance = 24;

    /// <summary>
    /// Returns the moment, in the file's own milliseconds, the card was gone — the end of the last
    /// frame still showing it — or <c>null</c> when it is not in this recording at all.
    /// </summary>
    public async Task<int?> FindAsync(
        string videoPath,
        (byte R, byte G, byte B) colour,
        CancellationToken cancellationToken = default)
    {
        // The whole frame averaged down to one pixel. A card that fills the screen averages to its
        // own colour; anything with an interface on it does not, whatever that interface looks
        // like. Three bytes per frame, so the head of a recording costs nothing to read.
        var pixels = await ExternalTool.RunBytesAsync(
            command,
            [
                "-v", "error",
                "-t", (LookMs / 1000).ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-i", videoPath,
                "-vf", $"fps={SamplesPerSecond}:round=up,scale=1:1",
                "-f", "rawvideo",
                "-pix_fmt", "rgb24",
                "-",
            ],
            cancellationToken);

        return EndOfCard(
            LastFrameShowing(pixels, colour, ToleratedGapMs * SamplesPerSecond / 1000),
            SamplesPerSecond);
    }

    /// <summary>
    /// The moment the card was gone, given the last sample still showing it: the <b>end</b> of that
    /// sample, not its start.
    /// <para>
    /// The start is a whole sample too early — the card is still on screen for all of the last
    /// sample that shows it. Every error in lining the film up would then pull the first step towards
    /// the card, and with margins measured at 11 to 29 ms on real takes, a sample's worth is enough to
    /// open the film on a frame of magenta.
    /// </para>
    /// </summary>
    /// <param name="lastFrame">The last sample showing the card, or <c>-1</c> for none.</param>
    /// <param name="samplesPerSecond">How often the recording was sampled.</param>
    internal static int? EndOfCard(int lastFrame, int samplesPerSecond)
        => lastFrame < 0 ? null : (int)Math.Ceiling((lastFrame + 1) * 1000.0 / samplesPerSecond);

    /// <summary>
    /// The last frame of a run of matching ones, or <c>-1</c> when none match.
    /// <para>
    /// A run, not the last match anywhere: the card is up once, at the head, and the search stops
    /// once it has stayed down for longer than <paramref name="toleratedGap"/>. An application that
    /// happens to fill the screen with this colour later in the film would otherwise be mistaken for
    /// it, and the film would be pinned to a moment minutes away from the right one.
    /// </para>
    /// <para>
    /// Separate from the tool that produces the pixels so that this rule can be argued about
    /// without producing a video first.
    /// </para>
    /// </summary>
    /// <param name="pixels">One frame per three bytes, red then green then blue.</param>
    /// <param name="colour">The card's colour.</param>
    /// <param name="toleratedGap">
    /// How many samples in a row may fail to match inside the card before it counts as down. See
    /// <see cref="ToleratedGapMs"/>; zero stops at the first one.
    /// </param>
    internal static int LastFrameShowing(
        ReadOnlySpan<byte> pixels,
        (byte R, byte G, byte B) colour,
        int toleratedGap = 0)
    {
        var last = -1;

        for (var i = 0; (i * 3) + 2 < pixels.Length; i++)
        {
            if (Matches(pixels[i * 3], pixels[(i * 3) + 1], pixels[(i * 3) + 2], colour))
                last = i;
            else if (last >= 0 && i - last > toleratedGap)
                break;
        }

        return last;
    }

    /// <summary>
    /// How long the picture may stop showing the card and still be inside it: a card that comes
    /// back within this long never really went.
    /// <para>
    /// A search that stops at the first frame that does not match lets one stray frame in the middle
    /// of the card end the card early, every step lined up that much too soon and the film opening
    /// on the rest of the card. Seen on a CI recording: one frame of the page from before the card,
    /// written by Playwright's recorder between the card's first and second frames, made the card
    /// seem to end at 0.44 s instead of 4.48 s, and the film began on 31 frames of magenta. The card is held for seconds, so a frame
    /// or two missing from it is a glitch in the recording, not the card coming down.
    /// </para>
    /// <para>
    /// A quarter of a second: six frames at Playwright's twenty-five a second against the one seen,
    /// and no more, because bridging works both ways. A stale frame of the card written just after
    /// it came down is bridged too, and moves the end late by up to this much — which keeps magenta
    /// out of the film, but shifts every step by as much, and no check would notice. It is also
    /// shorter than the pause after the card (<see cref="SlateCard.SettleAfterMs"/>), so the first step's own
    /// picture is never taken for part of the card.
    /// </para>
    /// </summary>
    internal const int ToleratedGapMs = 250;

    private static bool Matches(byte r, byte g, byte b, (byte R, byte G, byte B) colour)
        => Math.Abs(r - colour.R) <= Tolerance
            && Math.Abs(g - colour.G) <= Tolerance
            && Math.Abs(b - colour.B) <= Tolerance;
}

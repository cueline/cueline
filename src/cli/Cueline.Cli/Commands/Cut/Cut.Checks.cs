using System.Globalization;

using Cueline.Artifacts;
using Cueline.Playwright;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class Cut
{
    /// <summary>
    /// Where the clapperboard is in each take's recording, in that file's own milliseconds.
    /// <para>
    /// This is what ties the run's clock to the video's. The recorder noted when it took the card
    /// away; this finds the last frame still showing it, and the difference is how far the take's
    /// clock ran ahead of its file. See <c>Cueline.Slate</c> for why the gap cannot simply be
    /// worked out from the file's length.
    /// </para>
    /// <para>
    /// A card that cannot be found stops the render rather than producing a film that is quietly
    /// out of step, because the failure is fixable and silence about it is not: the recorder starts
    /// late, and on a slow machine it can start later than the card was held up for.
    /// </para>
    /// </summary>
    private static async Task<Dictionary<int, int>> ClapsAsync(
        TimelineDocument timeline,
        IReadOnlyDictionary<int, string> videos,
        StorySlug slug,
        CancellationToken cancellationToken = default)
    {
        var finder = new SlateFinder();
        var found = new Dictionary<int, int>();

        foreach (var (take, path) in videos)
        {
            // A take recorded before clapperboards existed, or by something that does not use one.
            if (timeline.Takes.FirstOrDefault(t => t.N == take)?.SlateEndedAtMs is null)
                continue;

            found[take] = await finder.FindAsync(path, SlateCard.Rgb, cancellationToken)
                ?? throw new RenderException(
                    $"The clapperboard is not in take {take} of '{slug}'. Playwright starts " +
                    "recording a second or two after it is asked to, and on a slow machine that can " +
                    "outlast the card. Raise SlateHold in the story's options and record " +
                    "again — without the card there is nothing to line the film up against.");
        }

        return found;
    }

    /// <summary>
    /// Looks for the clapperboard in the finished film, as <c>"encoding": { "slateCheck": ... }</c>
    /// asks: <c>"fail"</c> (the default), <c>"warn"</c> or <c>"off"</c>.
    /// <para>
    /// A failure by default, not a warning: a flash of magenta at the head of a take is exactly what
    /// a viewer notices and a warning in a scrolling console is exactly what nobody does.
    /// </para>
    /// <para>
    /// A rejected film does not stay under the finished film's name — the folder it is in was
    /// emptied for it, so anything picking films up by name would take the broken one. It is moved
    /// beside the recording as <c>&lt;name&gt;.rejected.mp4</c>, where it can be looked at, and it
    /// gets no subtitles, guide or poster.
    /// </para>
    /// </summary>
    private static async Task CheckForSlateAsync(
        string mode, string film, string setAside, FilmPlan plan, int fps, StorySlug slug, CancellationToken cancellationToken = default)
    {
        if (mode == SlateCheckOff)
            return;

        var leaks = await new SlateLeakCheck().FindAsync(film, plan, fps, cancellationToken);

        if (leaks.Count == 0)
            return;

        var at = string.Join(", ", leaks.Take(5).Select(ms => TimeSpan.FromMilliseconds(ms).ToString(@"mm\:ss\.fff", CultureInfo.InvariantCulture)));
        var seen = $"The clapperboard is in the film of '{slug}': {leaks.Count} frame(s) flashing magenta, at {at}.";

        if (mode == SlateCheckWarn)
        {
            Console.Error.WriteLine($"WARNING: {seen} Kept anyway, because \"encoding.slateCheck\" is \"warn\".");
            return;
        }

        File.Move(film, setAside, overwrite: true);

        throw new RenderException(
            $"{seen} The film was set aside as '{setAside}' so it can be looked at; there is no " +
            "finished film. This is a fault in lining the recording up, not in the story — report " +
            "it with the story's timeline.json and recording. If the application itself flashes " +
            "magenta at the start, set \"encoding\": { \"slateCheck\": \"warn\" } in cueline.json.");
    }

    private const string SlateCheckFail = "fail";
    /// <summary>
    /// Says, for each take recorded from the browser's screencast, how well the browser kept up: the
    /// frames it sent, those dropped and repeated, and its longest wait. A wait well over a frame is a
    /// stall the film shows as a freeze.
    /// </summary>
    internal static void ReportFrames(TimelineDocument timeline, string spoken, TextWriter output)
    {
        foreach (var take in timeline.Takes)
        {
            if (take.Frames is not { } frames)
                continue;

            output.WriteLine(
                $"frames {spoken,-5}  take {take.N}: {frames.Received} from the browser at {frames.Fps} fps · " +
                $"{frames.Dropped} dropped · {frames.Repeated} repeated · longest gap {frames.LongestGapMs} ms");
        }
    }

    /// <summary>
    /// Looks at the finished film for motion that jerks (<see cref="SmoothnessCheck"/>). Said as a
    /// warning and kept; with <paramref name="strict"/> (<c>--strict</c>), set aside and failed like a
    /// film with the clapperboard in it.
    /// </summary>
    private static async Task CheckSmoothnessAsync(
        string film, string setAside, FilmPlan plan, int fps, StorySlug slug, Language spoken, bool strict,
        CancellationToken cancellationToken = default)
    {
        var report = await new SmoothnessCheck().CheckAsync(film, plan, fps, cancellationToken);

        if (report.Clean)
        {
            Console.WriteLine(
                $"smooth {spoken,-5}  no repeated frames in motion · {report.Moving} of {report.Frames} recorded frame(s) moving");

            return;
        }

        var seen = SmoothnessProblem(report, slug, spoken);

        if (!strict)
        {
            Console.Error.WriteLine($"WARNING: {seen} Kept anyway; --strict fails a film like this.");
            return;
        }

        File.Move(film, setAside, overwrite: true);

        throw new RenderException(
            $"{seen} The film was set aside as '{setAside}' so it can be looked at, because --strict was given; " +
            "there is no finished film.");
    }

    /// <summary>What the smoothness check found, as one paragraph: where, and what usually causes it.</summary>
    internal static string SmoothnessProblem(SmoothnessReport report, StorySlug slug, Language spoken)
    {
        var parts = new List<string>();

        if (report.Stutters.Count > 0)
        {
            var where = string.Join(", ", report.Stutters.Take(5).Select(s =>
                $"every {Ordinal(s.Every)} frame at {Moment(s.FromMs)}–{Moment(s.ToMs)} ({s.Repeats} repeats)"));
            var more = report.Stutters.Count > 5 ? $" and {report.Stutters.Count - 5} more" : string.Empty;

            parts.Add(
                $"frames repeat on a beat — {where}{more}. That is a take recorded at another frame rate than " +
                "\"encoding.fps\": record it again");
        }

        if (report.Freezes.Count > 0)
        {
            var where = string.Join(", ", report.Freezes.Take(5).Select(f => $"{Moment(f.AtMs)} ({f.HeldMs} ms)"));
            var more = report.Freezes.Count > 5 ? $" and {report.Freezes.Count - 5} more" : string.Empty;

            parts.Add(
                $"the picture freezes in the middle of motion at {where}{more}. That is the browser falling behind " +
                "while it was recorded — a page that is heavy to draw, or a busy machine (see the 'frames' line: its " +
                "longest gap): lighten the page, or record it again on a less busy machine");
        }

        return $"The film of '{slug}' [{spoken}] does not run smoothly: {string.Join("; ", parts)}.";

        static string Moment(int ms) => TimeSpan.FromMilliseconds(ms).ToString(@"mm\:ss\.f", CultureInfo.InvariantCulture);

        // 11th, 12th and 13th take "th" although they end in 1, 2 and 3.
        static string Ordinal(int n) => n.ToString(CultureInfo.InvariantCulture) + ((n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch
        {
            1 => "st",
            2 => "nd",
            3 => "rd",
            _ => "th",
        });
    }

    private const string SlateCheckWarn = "warn";
    private const string SlateCheckOff = "off";

    /// <summary>
    /// The slate check the project asked for, read before anything is cut: a misspelt value found
    /// after a long encode wastes the encode.
    /// </summary>
    internal static string SlateCheckMode(string? asked)
    {
        var mode = string.IsNullOrWhiteSpace(asked) ? SlateCheckFail : asked.Trim().ToLowerInvariant();

        return mode is SlateCheckFail or SlateCheckWarn or SlateCheckOff
            ? mode
            : throw new RenderException(
                $"\"encoding.slateCheck\" is \"{asked}\" in cueline.json; it can be \"fail\", \"warn\" or \"off\".");
    }
}

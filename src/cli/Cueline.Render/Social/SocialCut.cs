using System.Globalization;
using System.Text;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// Makes a vertical or square version of a finished film: the film reframed by
/// <see cref="SocialCamera"/>, its slates fitted whole over a blurred copy of themselves, and its
/// subtitles burned in.
/// <para>
/// <b>Made from the finished film, not from the recordings.</b> The film is the one thing every
/// stretch, clip, inset, mark, card and slate has already been put together in, at the moments the
/// plan worked out — so the version cannot disagree with it about any of them, and nothing the cutter
/// knows has to be known twice. The cost is one more encode of the picture, at the same quality
/// setting, which a feed's own compression dwarfs.
/// </para>
/// <para>What each part of the film becomes:</para>
/// <list type="bullet">
/// <item><b>The recording</b> is seen through the camera's window, which follows what each step
/// touched. A close-up is followed inside the close-up.</item>
/// <item><b>The title card, the end slate and every clip</b> (an agenda, an animation) are fitted whole
/// — a page designed for a landscape screen, cut down to a third of its width, loses its words. Fitted
/// over a blurred, darkened copy of themselves rather than over black bars.</item>
/// <item><b>An inset</b> turns the camera towards it while it shows, when it fits in the window — it is
/// what the narrator is talking about. One too wide to fit is fitted whole, with the film round it.</item>
/// </list>
/// </summary>
internal sealed class SocialCut(CutOptions? options = null, string command = FfmpegCommands.Ffmpeg)
{
    private readonly CutOptions _options = options ?? new CutOptions();

    /// <summary>
    /// How close two stretches fitted whole may come before the stretch between them is fitted too:
    /// a camera that cuts in for half a second between two slates is a flicker.
    /// </summary>
    internal const int FitGapMs = 1000;

    /// <summary>Makes one version of <paramref name="film"/> and returns where it landed.</summary>
    public async Task<string> MakeAsync(
        FilmPlan plan, string film, SocialFormat format, string outputPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(format);

        if (!File.Exists(film))
            throw new RenderException($"There is no film at '{Path.GetFullPath(film)}' to make the {format.Name} version of.");

        outputPath = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        // Everything ffmpeg reads besides the film goes in a folder of its own, and ffmpeg is started
        // there, so the graph names the files without a path — a Windows path in a filter graph has a
        // colon in it, which the graph reads as the start of the next option.
        var work = Path.Combine(_options.TemporaryDirectory ?? Path.GetTempPath(), $"cueline-{format.Name}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(work);

        try
        {
            var window = SocialCamera.Window(_options.Width, _options.Height, format);
            var path = SocialCamera.Path(Scene(plan, window));

            // A camera that never moves gets no commands at all: sendcmd refuses an empty file.
            if (path.Count > 1)
                await File.WriteAllTextAsync(Path.Combine(work, CameraFile), Commands(path, window), cancellationToken);

            var subtitles = Subtitles.Pieces(plan, format.LineChars).Count > 0;

            if (subtitles)
                await File.WriteAllTextAsync(
                    Path.Combine(work, SubtitleFile), BurnedSubtitles.Script(plan, format),
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken);

            var filters = Filters(plan, format, window, path[0], moving: path.Count > 1, subtitles);
            var arguments = new List<string> { "-y", "-i", Path.GetFullPath(film) };

            using var scratch = FfmpegScratch.In(work);

            arguments.AddRange(await scratch.FilterGraphAsync(filters, cancellationToken));

            // The film's own sound, chapters and comment, as they are: nothing about them changes
            // with the shape of the picture.
            arguments.AddRange(["-map", "[video]", "-map", "0:a?", "-c:a", "copy"]);
            arguments.AddRange(new Cutter(_options).Encoding(plan.DurationMs, outputPath));

            await ExternalTool.RunAsync(command, arguments, input: null, cancellationToken, workingDirectory: work);
        }
        finally
        {
            try
            {
                Directory.Delete(work, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A temporary folder left behind is swept by the cache's own pruning — and a failure
                // to delete it must not hide why ffmpeg failed.
            }
        }

        return outputPath;
    }

    /// <summary>
    /// Says plainly, before anything is encoded, when the ffmpeg here cannot burn subtitles: the
    /// <c>subtitles</c> filter needs a build with libass, and a build without it fails the encode with
    /// a line about a filter nobody asked for by name.
    /// </summary>
    public static async Task RequireSubtitlesAsync(string command = FfmpegCommands.Ffmpeg, CancellationToken cancellationToken = default)
    {
        if (await CanBurnSubtitlesAsync(command, cancellationToken))
            return;

        throw new RenderException(MissingLibass);
    }

    /// <summary>Whether this ffmpeg has the <c>subtitles</c> filter — that is, was built with libass.</summary>
    public static async Task<bool> CanBurnSubtitlesAsync(string command = FfmpegCommands.Ffmpeg, CancellationToken cancellationToken = default)
    {
        string filters;

        try
        {
            filters = await ExternalTool.RunAsync(command, ["-hide_banner", "-filters"], input: null, cancellationToken);
        }
        catch (RenderException)
        {
            return false;
        }

        return filters
            .Split('\n')
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Any(words => words.Length >= 2 && words[1] == "subtitles");
    }

    /// <summary>What to do about an ffmpeg without libass.</summary>
    public const string MissingLibass =
        "The vertical and square versions (\"encoding.formats\", --formats) burn the subtitles into the picture, " +
        "and this ffmpeg cannot: it was built without libass, so it has no 'subtitles' filter. Install a full " +
        "build — 'cueline install ffmpeg' (the gyan.dev full build on Windows, Homebrew's on macOS), or " +
        "'sudo apt-get install ffmpeg' on Debian and Ubuntu, whose package has it — or take \"formats\" out.";

    private const string CameraFile = "camera.txt";
    private const string SubtitleFile = "subtitles.ass";

    /// <summary>The name the graph gives the crop the camera's commands are sent to.</summary>
    private const string CropName = "crop@camera";

    /// <summary>
    /// The camera's path as commands for ffmpeg's <c>sendcmd</c>: at each moment the window moves, where
    /// it moves to.
    /// <para>
    /// Commands, not one expression of time. An expression would have to hold the whole path —
    /// thousands of pieces in a film of a few minutes, nested one inside the next, past what ffmpeg's
    /// parser is built for — while a command file is one short line per frame the camera moves, read
    /// as it plays, however long the film.
    /// </para>
    /// </summary>
    internal string Commands(IReadOnlyList<CameraPosition> path, (int Width, int Height) window)
    {
        var text = new StringBuilder();
        var vertical = window.Height < _options.Height;

        foreach (var position in path.Skip(1))
        {
            // Floored to the millisecond, so the command is due by the frame it belongs to and not one later.
            var at = Math.Floor(position.Frame * 1000.0 / _options.Fps) / 1000.0;

            text.Append(at.ToString("0.000", CultureInfo.InvariantCulture))
                .Append(' ').Append(CropName).Append(" x ").Append(Number(position.X));

            if (vertical)
                text.Append(", ").Append(CropName).Append(" y ").Append(Number(position.Y));

            text.Append(";\n");
        }

        return text.ToString();
    }

    /// <summary>
    /// The whole filter graph. Internal so a test can read it: which stretch is fitted and which is
    /// followed is decided here, and the alternative to reading it is producing a version and watching.
    /// </summary>
    internal string Filters(
        FilmPlan plan, SocialFormat format, (int Width, int Height) window, CameraPosition start, bool moving, bool subtitles)
    {
        var (ow, oh) = (format.Width, format.Height);
        var fitted = Fitted(plan, window);
        var filters = new List<string>();

        var follow = (moving ? $"sendcmd=f={CameraFile}," : string.Empty) + $"{CropName}=w={window.Width}:h={window.Height}:x={start.X}:y={start.Y}," +
            $"scale={ow}:{oh},setsar=1";

        var framed = subtitles ? "[framed]" : "[video]";

        if (fitted.Count == 0)
        {
            filters.Add($"[0:v]{follow}{framed}");
        }
        else
        {
            // The background is made small before it is blurred: a blur that wide on the whole picture is
            // most of the encode's time, and nobody can tell the difference once it is blurred.
            var (bw, bh) = (Even(ow / 8), Even(oh / 8));
            var enable = string.Join("+", fitted.Select(f => $"between(t,{ClampedSeconds(f.FromMs)},{ClampedSeconds(f.ToMs - 1)})"));

            filters.Add($"[0:v]split=2[camera][wide]");
            filters.Add($"[camera]{follow}[follow]");
            filters.Add($"[wide]split=2[back][front]");
            filters.Add(
                $"[back]scale={bw}:{bh}:force_original_aspect_ratio=increase,crop={bw}:{bh},boxblur=6:2," +
                $"scale={ow}:{oh},eq=brightness=-0.12,setsar=1[blurred]");
            filters.Add($"[front]scale={ow}:{oh}:force_original_aspect_ratio=decrease:force_divisible_by=2,setsar=1[whole]");
            filters.Add($"[blurred][whole]overlay=(W-w)/2:(H-h)/2[fit]");
            filters.Add($"[follow][fit]overlay=0:0:enable='{enable}'{framed}");
        }

        if (subtitles)
            filters.Add($"[framed]subtitles=f={SubtitleFile}[video]");

        return string.Join(";", filters);
    }

    /// <summary>
    /// The scene the camera works in: the film, the window, every aim — the steps' and the insets' — and
    /// every cut, where the window jumps instead of gliding.
    /// </summary>
    internal CameraScene Scene(FilmPlan plan, (int Width, int Height) window)
    {
        var aims = SocialCamera.Aims(plan.Targets, _options.Width, _options.Height, window);
        var steps = aims.OrderBy(a => a.AtMs).ToList();
        var snaps = new List<int> { 0 };
        var at = _options.LeadInMs;

        foreach (var segment in plan.Segments)
        {
            snaps.Add(at);
            at += segment.DurationMs;
        }

        // Coming back from a stretch fitted whole is a cut too.
        snaps.AddRange(Fitted(plan, window).Select(f => f.ToMs));

        foreach (var (inset, from, to, _) in Insets(window).Where(i => i.Fits))
        {
            // While the inset shows, it is what the camera looks at; steps that begin meanwhile wait for
            // it to go, and then the camera goes back to whatever the latest of them looked at — a step's
            // aim, never an earlier inset's, and the latest in time, not the last one added.
            var back = steps.Where(a => a.AtMs < to).Select(a => (CameraAim?)a).LastOrDefault();

            aims.RemoveAll(a => a.AtMs > from && a.AtMs < to);
            aims.Add(new CameraAim(Math.Max(0, from - SocialCamera.LeadMs), inset));

            if (back is { } previous)
                aims.Add(previous with { AtMs = to });
        }

        return new CameraScene(
            _options.Width, _options.Height, window.Width, window.Height, _options.Fps, plan.DurationMs, aims, snaps);
    }

    /// <summary>
    /// The stretches of the film seen whole, fitted into the version: the title card, the end slate,
    /// every clip, and every inset too wide for the window — merged where they nearly meet.
    /// </summary>
    internal List<(int FromMs, int ToMs)> Fitted(FilmPlan plan, (int Width, int Height) window)
    {
        var spans = new List<(int FromMs, int ToMs)>();

        if (_options.LeadInMs > 0)
            spans.Add((0, _options.LeadInMs));

        var at = _options.LeadInMs;

        foreach (var segment in plan.Segments)
        {
            if (segment.Clip is not null)
                spans.Add((at, at + segment.DurationMs));

            at += segment.DurationMs;
        }

        spans.AddRange(Insets(window).Where(i => !i.Fits).Select(i => (i.FromMs, i.ToMs)));

        if (plan.TrailMs is > 0 and var trail)
            spans.Add((plan.DurationMs - trail, plan.DurationMs));

        var merged = new List<(int FromMs, int ToMs)>();

        foreach (var (from, to) in spans.Where(s => s.ToMs > s.FromMs).OrderBy(s => s.FromMs))
        {
            if (merged.Count > 0 && from - merged[^1].ToMs < FitGapMs)
                merged[^1] = (merged[^1].FromMs, Math.Max(merged[^1].ToMs, to));
            else
                merged.Add((from, to));
        }

        return merged;
    }

    /// <summary>
    /// Every inset, where it sits in the film and when it shows — fade out included — and whether it
    /// fits in the window, so the camera can turn to it.
    /// <para>
    /// Where it sits is worked out as the cutter places it: the largest content box for its size and
    /// position, with the frame round it, the margin away from its edges. The picture inside can be
    /// narrower than that box, never wider, so the box is what the window has to hold — at worst it
    /// frames a little of the film beside a narrow inset.
    /// </para>
    /// </summary>
    private IEnumerable<(Rect Box, int FromMs, int ToMs, bool Fits)> Insets((int Width, int Height) window)
    {
        var look = _options.InsetLook;
        var frame = look.BorderPx + look.OutlinePx;

        foreach (var layer in _options.Insets)
        {
            var (width, height) = look.ContentBox(_options.Width, _options.Height, layer.Size, layer.Position);
            var (w, h) = (width + (2 * frame), height + (2 * frame));
            var place = InsetPlaces.Parse(layer.Position);

            var x = place is InsetPlace.TopLeft or InsetPlace.BottomLeft or InsetPlace.Left
                ? look.MarginPx
                : _options.Width - look.MarginPx - w;

            var y = place switch
            {
                InsetPlace.TopLeft or InsetPlace.TopRight => look.MarginPx,
                InsetPlace.BottomLeft or InsetPlace.BottomRight => _options.Height - look.MarginPx - h,
                _ => (_options.Height - h) / 2,
            };

            var fade = Math.Min(look.FadeMs, layer.Ms / 3);

            yield return (new Rect(x, y, w, h), layer.AtMs, layer.AtMs + layer.Ms + fade, w <= window.Width && h <= window.Height);
        }
    }

    private static string ClampedSeconds(int ms) => Seconds(Math.Max(0, ms));
}

using System.Globalization;
using System.Text;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// Joins stretches of finished films into one — what a "What's new" film is: a slate, then the new
/// stories and chapters, each cut out of the film it was already in.
/// <para>
/// From the finished films, not from their recordings. Each one was already planned, narrated, dressed
/// and checked; cutting it again from its takes would mean planning several stories into one timeline,
/// and every rule the plan holds to — clapperboards, cuts, clips — would have to hold across stories
/// too. A stretch of a finished film is exactly what the viewer of that film saw.
/// </para>
/// <para>
/// One encode, like the cutter: every stretch is trimmed, brought to the film's size and rate, and
/// joined in one graph, with silence where a stretch has no sound so that picture and sound stay
/// together across every join.
/// </para>
/// </summary>
internal sealed class Compilation(CutOptions? options = null, string command = FfmpegCommands.Ffmpeg)
{
    private readonly CutOptions _options = options ?? new CutOptions();

    /// <summary>Joins the stretches and returns where the film landed.</summary>
    public async Task<string> JoinAsync(
        IReadOnlyList<CompilationPiece> pieces,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pieces);

        if (pieces.Count == 0)
            throw new RenderException("There is nothing to join: no stretch of any film was named.");

        foreach (var piece in pieces)
        {
            if (!File.Exists(piece.File))
                throw new RenderException($"'{Path.GetFullPath(piece.File)}' is not there, and a film made of films needs it.");
        }

        outputPath = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        var arguments = new List<string> { "-y" };
        arguments.AddRange(Inputs(pieces));

        var duration = pieces.Sum(p => p.DurationMs);
        var chapters = _options.Chapters.Count > 0;

        using var scratch = new FfmpegScratch(_options.TemporaryDirectory);

        if (chapters)
            arguments.AddRange(await scratch.ChaptersAsync(_options.Chapters, duration, cancellationToken));

        // As in Cutter: a compilation of many films has a graph too long for a Windows command line.
        arguments.AddRange(await scratch.FilterGraphAsync(Filters(pieces), cancellationToken));
        arguments.AddRange(["-map", "[video]", "-map", "[audio]"]);

        if (chapters)
            arguments.AddRange(["-map_chapters", InputCount(pieces).ToString(CultureInfo.InvariantCulture)]);

        var cutter = new Cutter(_options, command);

        arguments.AddRange(cutter.AudioEncoding());
        arguments.AddRange(cutter.Tags());
        arguments.AddRange(cutter.Encoding(duration, outputPath));

        await ExternalTool.RunAsync(command, arguments, input: null, cancellationToken);

        return outputPath;
    }

    /// <summary>
    /// The inputs: every stretch's file, in order, then a silence for each stretch without sound.
    /// Internal so a test can check that what is opened is what the graph refers to.
    /// </summary>
    internal IReadOnlyList<string> Inputs(IReadOnlyList<CompilationPiece> pieces)
    {
        var arguments = new List<string>();

        foreach (var piece in pieces)
        {
            arguments.AddRange(piece.Still
                ? Still(Path.GetFullPath(piece.File), piece.DurationMs, _options.Fps)
                : ["-i", Path.GetFullPath(piece.File)]);
        }

        foreach (var piece in pieces.Where(p => !p.HasAudio))
            arguments.AddRange(["-f", "lavfi", "-t", Seconds(piece.DurationMs), "-i", $"anullsrc=r={Cutter.SampleRate}:cl=mono"]);

        return arguments;
    }

    private static int InputCount(IReadOnlyList<CompilationPiece> pieces) => pieces.Count + pieces.Count(p => !p.HasAudio);

    /// <summary>
    /// The whole graph. Every stretch comes out exactly its own length in picture and in sound — held
    /// on its last frame, padded with silence — because concat joins what it is given end to end, and a
    /// stretch whose sound is a frame short moves every sentence after it by that frame.
    /// </summary>
    internal string Filters(IReadOnlyList<CompilationPiece> pieces)
    {
        var filters = new List<string>();
        var joined = new StringBuilder();
        var silence = pieces.Count;

        for (var i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            var length = Seconds(piece.DurationMs);
            var size = Fit(_options.Width, _options.Height);

            filters.Add(piece.Still
                ? $"[{i}:v]{size},fps={_options.Fps},trim=duration={length},setpts=PTS-STARTPTS[v{i}]"
                : $"[{i}:v]trim=start={Seconds(piece.FromMs)}:end={Seconds(piece.ToMs)},setpts=PTS-STARTPTS,fps={_options.Fps},{size}," +
                  $"tpad=stop_mode=clone:stop_duration={length},trim=duration={length}[v{i}]");

            filters.Add(piece.HasAudio
                ? $"[{i}:a]atrim=start={Seconds(piece.FromMs)}:end={Seconds(piece.ToMs)},asetpts=PTS-STARTPTS," +
                  $"aresample={Cutter.SampleRate},aformat=channel_layouts=mono,apad,atrim=duration={length}[a{i}]"
                : $"[{silence++}:a]atrim=duration={length},asetpts=PTS-STARTPTS[a{i}]");

            joined.Append(CultureInfo.InvariantCulture, $"[v{i}][a{i}]");
        }

        filters.Add($"{joined}concat=n={pieces.Count}:v=1:a=1[video][audio]");

        return string.Join(";", filters);
    }

    /// <summary>
    /// The subtitles of the joined film: every cue of every stretch that falls in it, moved to where the
    /// stretch now starts and cut at its edges.
    /// </summary>
    public static string Subtitles(IReadOnlyList<CompilationPiece> pieces)
    {
        ArgumentNullException.ThrowIfNull(pieces);

        var text = new StringBuilder("WEBVTT\n");
        var at = 0;

        foreach (var piece in pieces)
        {
            if (piece.Subtitles is { } path && File.Exists(path))
            {
                foreach (var (from, to, words) in Cues(File.ReadAllText(path)))
                {
                    var start = Math.Max(from, piece.FromMs);
                    var end = Math.Min(to, piece.ToMs);

                    if (end <= start)
                        continue;

                    text.Append('\n')
                        .Append(CueTimes.Vtt(start - piece.FromMs + at)).Append(" --> ").Append(CueTimes.Vtt(end - piece.FromMs + at)).Append('\n')
                        .Append(words).Append('\n');
                }
            }

            at += piece.DurationMs;
        }

        return text.ToString();
    }

    /// <summary>The cues of a WebVTT file as Cueline writes them: a timing line, then the words up to a blank line.</summary>
    internal static IEnumerable<(int FromMs, int ToMs, string Words)> Cues(string vtt)
    {
        var lines = vtt.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var arrow = lines[i].IndexOf("-->", StringComparison.Ordinal);

            if (arrow < 0)
                continue;

            if (!CueTimes.TryReadVtt(lines[i][..arrow].Trim(), out var from) || !CueTimes.TryReadVtt(lines[i][(arrow + 3)..].Trim().Split(' ')[0], out var to))
                continue;

            var words = new List<string>();

            while (i + 1 < lines.Length && lines[i + 1].Length > 0)
                words.Add(lines[++i]);

            yield return (from, to, string.Join('\n', words));
        }
    }
}

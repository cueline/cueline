using System.Globalization;

using static Cueline.Render.FfmpegValues;

namespace Cueline.Render;

/// <summary>
/// Turns a plan into a file: one pass of ffmpeg that keeps the stretches worth keeping, joins them,
/// and lays the narration over the result.
/// <para>
/// One pass rather than several because every extra encode of the same picture loses a little more
/// of it, and because a half-finished intermediate left on disk after a failure is worse than
/// nothing.
/// </para>
/// </summary>
internal sealed partial class Cutter(CutOptions? options = null, string command = FfmpegCommands.Ffmpeg)
{
    private readonly CutOptions _options = options ?? new CutOptions();

    /// <summary>
    /// Cuts the film and returns where it landed.
    /// </summary>
    /// <param name="plan">What survives, where it lands, and how long the result is.</param>
    /// <param name="videos">
    /// Each take's recording, by take number. A story recorded in one sitting has one; one that
    /// changed identity partway has several, and they are joined in order.
    /// </param>
    /// <param name="clipRoot">The folder the narration clips are named relative to.</param>
    /// <param name="outputPath">Where to write the film.</param>
    /// <param name="cancellationToken">Stops the encode.</param>
    public async Task<string> CutAsync(
        FilmPlan plan,
        IReadOnlyDictionary<int, string> videos,
        string clipRoot,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(videos);

        // One input per take that survives, in the order they were recorded. ffmpeg refers to
        // inputs by position, so this order is also what the filter graph is written against.
        var takes = plan.Segments.Where(s => s.Clip is null).Select(s => s.Take).Distinct().Order().ToList();
        var inputs = takes.Select((take, index) => (take, index)).ToDictionary(x => x.take, x => x.index);

        RequireRecordings(takes, videos);

        outputPath = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        var arguments = new List<string> { "-y" };

        foreach (var take in takes)
            arguments.AddRange(["-i", Path.GetFullPath(videos[take])]);

        // Relative to the clip folder, which is where ffmpeg is started. A long film has a voice clip
        // per paragraph — a hundred and seventy-six of them in a thirty-minute one — and written out
        // in full their paths alone are most of what Windows allows a command line to be.
        foreach (var clip in plan.Clips)
            arguments.AddRange(["-i", clip.File]);

        arguments.AddRange(PictureInputs());

        // After the recordings and the dressing pictures, so their input numbers do not depend on
        // whether the film has clips or insets.
        arguments.AddRange(LayerInputs(plan));

        using var scratch = new FfmpegScratch(_options.TemporaryDirectory);

        // Last of all inputs, so that no stream the filter graph refers to by position moves.
        var chapters = _options.Chapters.Count > 0;

        if (chapters)
            arguments.AddRange(await scratch.ChaptersAsync(_options.Chapters, plan.DurationMs, cancellationToken));

        arguments.AddRange(MusicAndVideoInputs());

        // A long film cut in many places has a graph too long for a Windows command line.
        arguments.AddRange(await scratch.FilterGraphAsync(FromBlack(Filters(plan, inputs)), cancellationToken));
        arguments.AddRange(Maps(plan, inputs.Count, chapters));
        arguments.AddRange(Encoding(plan.DurationMs, outputPath));

        await ExternalTool.RunAsync(command, arguments, input: null, cancellationToken, workingDirectory: Path.GetFullPath(clipRoot));

        return outputPath;
    }

    /// <summary>Refuses a plan that keeps a take with no recording on disk.</summary>
    private static void RequireRecordings(List<int> takes, IReadOnlyDictionary<int, string> videos)
    {
        foreach (var take in takes)
        {
            if (!videos.TryGetValue(take, out var path) || !File.Exists(path))
                throw new RenderException(
                    $"There is no recording of take {take}. A film is cut from one — run the story " +
                    "first, with a folder to record into.");
        }
    }

    /// <summary>The inputs of the pictures laid on the film or joined to it: a mark, a card, an end slate.</summary>
    private List<string> PictureInputs()
    {
        var arguments = new List<string>();

        if (_options.Watermark is { } watermark)
        {
            arguments.AddRange(["-i", Required(watermark.File, path =>
                $"The watermark '{path}' is not there. It is named by \"look.watermark.file\" in the project " +
                "configuration, and paths are read relative to the project rather than to wherever the command was typed.")]);
        }

        if (_options.Bumper is { } bumper)
            arguments.AddRange(Still(Required(bumper.File, path => $"The title card '{path}' is not there."), bumper.Ms));

        if (_options.Outro is { } outro)
            arguments.AddRange(Still(Required(outro.File, path => $"The end slate '{path}' is not there."), outro.Ms));

        return arguments;
    }

    /// <summary>The inputs after the chapters: the music, then the project's own opening and closing videos.</summary>
    private List<string> MusicAndVideoInputs()
    {
        var arguments = new List<string>();

        // After the chapters, for the same reason: no earlier input moves when a film has music.
        // Looped, because a track is rarely as long as the film; the graph cuts it.
        if (_options.Music is { } music)
        {
            arguments.AddRange(["-stream_loop", "-1", "-i", Required(music.File, path =>
                $"The music '{path}' is not there. It is named by \"look.music.file\" in cueline.json; a bare name is " +
                "looked for in the project's assets folder.")]);
        }

        // After the music, for the same reason: no earlier input moves when a film opens or closes
        // on a video of its own.
        foreach (var (video, what) in DressingVideos())
        {
            arguments.AddRange(["-i", Required(video.File, path =>
                $"The {what} video '{path}' is not there. It is named by \"look.{what}.video\" in cueline.json; a bare " +
                "name is looked for in the project's assets folder.")]);
        }

        return arguments;
    }

    /// <summary>What goes into the film: the picture, the chapters, the sound, and the end slate's length.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="takes">How many recordings are inputs.</param>
    /// <param name="chapters">Whether the chapters are an input.</param>
    private List<string> Maps(FilmPlan plan, int takes, bool chapters)
    {
        var arguments = new List<string>();

        arguments.AddRange(["-map", OpenedLabel]);

        if (chapters)
            arguments.AddRange(["-map_chapters", (takes + plan.Clips.Count + Dressings + LayerInputCount(plan)).ToString(CultureInfo.InvariantCulture)]);

        if (plan.Clips.Count > 0 || _options.Music is not null || DressingSounds || ClipSoundsOf(plan).Any())
            arguments.AddRange(["-map", "[audio]", .. AudioEncoding()]);

        // How long the end slate is, written into the film itself, so that a "What's new" film cut out
        // of this one later leaves out exactly this slate — not whatever cueline.json says by then.
        arguments.AddRange(Tags(plan.TrailMs is > 0 and var trail ? $"{TrailTag}{trail.ToString(CultureInfo.InvariantCulture)}" : null));

        return arguments;
    }

    /// <summary>
    /// The film's own tags: its comment — <paramref name="trail"/> first, then the AI-narration notice — and
    /// the notice's keyword. A film nobody narrates gets no notice.
    /// </summary>
    internal IReadOnlyList<string> Tags(string? trail = null)
    {
        if (_options.Narrators.Count == 0)
            return trail is null ? [] : ["-metadata", $"comment={trail}"];

        var notice = NarrationNotice.Comment(_options.Narrators);

        return
        [
            "-metadata", $"comment={(trail is null ? notice : $"{trail}; {notice}")}",
            "-metadata", $"keywords={NarrationNotice.Keyword}",
        ];
    }

    /// <summary>
    /// What the film's comment starts with when it ends on an end slate, followed by the slate's length
    /// in milliseconds. Read back by <see cref="FilmProbe.TrailMsAsync"/>.
    /// </summary>
    public const string TrailTag = "cueline:trailMs=";

    /// <summary>The sample rate of every sound in a film.</summary>
    internal const int SampleRate = 48000;

    /// <summary>How a film's sound is written: AAC, mono, at <see cref="SampleRate"/>.</summary>
    // twoloop on purpose: ffmpeg 9.1 changed the default AAC coder from twoloop to nmr, which never ends on
    // mono 192k when sound follows silence. Earlier versions used twoloop, so the audio of 9.0 and older is
    // byte-identical.
    internal string[] AudioEncoding() => ["-c:a", "aac", "-aac_coder", "twoloop", "-ar", Number(SampleRate), "-ac", "1", "-b:a", _options.AudioBitrate];

    /// <summary>The limiter after narration and music are mixed. See <see cref="Filters"/>.</summary>
    internal const string Limiter = "alimiter=limit=0.944:attack=5:release=50:level=0:latency=1";

    /// <summary>How many pictures are laid on the film or joined to it: a mark, a card, an end slate.</summary>
    private int Dressings
        => (_options.Watermark is null ? 0 : 1) + (_options.Bumper is null ? 0 : 1) + (_options.Outro is null ? 0 : 1);

    /// <summary>Whether anything is joined before or after the film: a video of the project's own, a card, an end slate.</summary>
    private bool Joined => _options.Bumper is not null || _options.Outro is not null || DressingVideos().Any();

    /// <summary>
    /// The project's own videos joined before and after the film, in the order they are opened: the
    /// opening one, then the closing one — each with the word <c>cueline.json</c> files it under.
    /// </summary>
    private IEnumerable<(DressingVideoOptions Video, string What)> DressingVideos()
    {
        if (_options.OpeningVideo is { } opening)
            yield return (opening, "opening");

        if (_options.ClosingVideo is { } closing)
            yield return (closing, "closing");
    }

    /// <summary>Whether a video joined before or after the film brings sound of its own.</summary>
    private bool DressingSounds => DressingVideos().Any(v => v.Video.HasAudio);

    /// <summary>The clips spliced into the film, in the order they appear in it.</summary>
    private static List<FilmSegment> Spliced(FilmPlan plan) => [.. plan.Segments.Where(s => s.Clip is not null)];
}
